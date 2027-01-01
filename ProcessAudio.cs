// SPDX-License-Identifier: MIT
// Windows process loopback. Only the application picker and the audio worker
// use these APIs. No samples are captured by the picker.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

[ComVisible(true), Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ILoopbackFinished {
 [PreserveSig] int ActivateCompleted(IntPtr operation);
}

// The completion may arrive on any Windows MTA thread. This callback owns
// no UI state or apartment-bound resources. Explicitly advertise agility.
[ComVisible(true), Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAgileObject {}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class LoopbackFinished : ILoopbackFinished, IAgileObject {
 [ComImport,Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Operation {
  [PreserveSig] int GetActivateResult(out int result,out IntPtr client);
 }
 readonly object gate=new object();
 bool done,abandoned;
 IntPtr memory,ready;
 Exception error;

 // A 64-bit PROPVARIANT containing a VT_BLOB followed by its 12-byte
 // AUDIOCLIENT_ACTIVATION_PARAMS. Keep both alive through async completion.
 [StructLayout(LayoutKind.Explicit,Size=40)]
 internal struct Request {
  [FieldOffset(0)] public ushort Type;
  [FieldOffset(8)] public uint ByteCount;
  [FieldOffset(16)] public IntPtr Data;
  [FieldOffset(24)] public int ActivationType;
  [FieldOffset(28)] public int TargetProcessId;
  [FieldOffset(32)] public int LoopbackMode;
 }
 internal LoopbackFinished(int pid,bool exclude){
  memory=Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(Request)));
  var request=new Request{Type=65,ByteCount=12,Data=IntPtr.Add(memory,24),
   ActivationType=1,TargetProcessId=pid,LoopbackMode=exclude?1:0};
  Marshal.StructureToPtr(request,memory,false);
 }
 internal IntPtr Parameters {get{return memory;}}
 public int ActivateCompleted(IntPtr operation){
  // Read the result from the operation supplied to this callback, before
  // waking the audio worker. The operation pointer is borrowed from Windows.
  IntPtr client=IntPtr.Zero;
  Exception problem=null;
  try{
   if(operation==IntPtr.Zero)throw new InvalidOperationException("Missing activation operation.");
   object wrapper=Marshal.GetObjectForIUnknown(operation);
   try{
    int result;
    int hr=((Operation)wrapper).GetActivateResult(out result,out client);
    if(hr<0)problem=ProcessAudio.Failure("GetActivateResult",hr);
    else if(result<0)problem=ProcessAudio.Failure("audio client activation",result);
    else if(client==IntPtr.Zero)problem=new InvalidOperationException("GetActivateResult returned no audio client.");
   }finally{
    // Drop only the extra reference acquired by GetObjectForIUnknown.
    if(Marshal.IsComObject(wrapper))Marshal.ReleaseComObject(wrapper);
   }
  }catch(Exception e){problem=ProcessAudio.Failure("activation callback",e.HResult,e);}

  lock(gate){
   if(!abandoned&&!done){
    // Both threads are in the MTA. Transfer the owned result pointer once.
    if(problem==null){ready=client;client=IntPtr.Zero;}
    error=problem;done=true;Monitor.PulseAll(gate);
   }
  }
  // Release a failed, duplicate or late result on this callback thread.
  if(client!=IntPtr.Zero)Marshal.Release(client);
  return 0;
 }
 internal bool Wait(int milliseconds){
  lock(gate){if(!done)Monitor.Wait(gate,milliseconds);return done;}
 }
 internal IntPtr Take(){
  lock(gate){
   if(error!=null)throw error;
   if(ready==IntPtr.Zero)throw new InvalidOperationException("No pending audio client.");
   IntPtr client=ready;ready=IntPtr.Zero;return client;
  }
 }
 internal void Close(bool pending){
  IntPtr unused;
  lock(gate){
   abandoned=true;unused=ready;ready=IntPtr.Zero;
   if(done)pending=false;
  }
  if(unused!=IntPtr.Zero)Marshal.Release(unused);
  if(!pending)Free();
 }
 internal void Free(){
  IntPtr p=Interlocked.Exchange(ref memory,IntPtr.Zero);
  if(p!=IntPtr.Zero)Marshal.FreeCoTaskMem(p);
  GC.SuppressFinalize(this);
 }
 // If Windows is late, its reference to our callback keeps the request alive
 // even after the audio worker gives up and releases its operation.
 ~LoopbackFinished(){Free();}
}

internal static class ProcessAudio {
 [DllImport("Mmdevapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int ActivateAudioInterfaceAsync(string path,ref Guid iid,IntPtr parameters,
  [MarshalAs(UnmanagedType.Interface)] ILoopbackFinished handler,out IntPtr operation);

 internal static InvalidOperationException Failure(string stage,int hr,Exception cause=null){
  return new InvalidOperationException("Windows app audio failed during "+stage+" (0x"+hr.ToString("X8")+").",cause);
 }
 static void Release(object value){
  if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);
 }
 static bool Supported {get{return IntPtr.Size==8&&Environment.OSVersion.Platform==PlatformID.Win32NT;}}
 public static IAudioClient Activate(int targetPid,bool exclude){
  if(targetPid<=0)throw new ArgumentOutOfRangeException("targetPid");
  if(!Supported)throw new PlatformNotSupportedException("App audio requires 64-bit Windows 11.");
  if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.MTA)
   throw new InvalidOperationException("Open app audio on an MTA audio worker.");
  using(var self=Process.GetCurrentProcess()){
   if(exclude){
    if(targetPid!=self.Id)throw new ArgumentException("All PC audio must exclude SoundFlip.");
   }else{
    if(Ancestors(self.Id).Contains(targetPid))
     throw new InvalidOperationException("Select an app outside the SoundFlip process tree.");
    using(var selected=Process.GetProcessById(targetPid)){
     if(selected.SessionId!=self.SessionId||selected.HasExited)
      throw new InvalidOperationException("Select a running app in this Windows session.");
    }
   }
  }
  Guid iid=typeof(IAudioClient).GUID;
  var completion=new LoopbackFinished(targetPid,exclude);
  IntPtr operation=IntPtr.Zero,raw=IntPtr.Zero;
  object wrapper=null;
  bool pending=false;
  try{
   int hr;
   try{hr=ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref iid,completion.Parameters,completion,out operation);}
   catch(Exception e){throw Failure("ActivateAudioInterfaceAsync",e.HResult,e);}
   if(hr<0)throw Failure("ActivateAudioInterfaceAsync",hr);
   pending=true;
   if(!completion.Wait(5000))throw new TimeoutException("Timed out waiting for the Windows audio activation callback.");
   pending=false;
   raw=completion.Take();
   try{
    wrapper=Marshal.GetObjectForIUnknown(raw);
    var client=(IAudioClient)wrapper;
    wrapper=null;return client;
   }catch(Exception e){throw Failure("IAudioClient binding",e.HResult,e);}
  }finally{
   Release(wrapper);
   if(raw!=IntPtr.Zero)Marshal.Release(raw);
   if(operation!=IntPtr.Zero)Marshal.Release(operation);
   completion.Close(pending);
   GC.KeepAlive(completion);
  }
 }

 // IMMDevice.Activate, IAudioSessionManager2, IAudioSessionEnumerator,
 // IAudioSessionControl2. Unused methods are vtable slots only.
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface AudioDevice {
  void Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)] out object manager);
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Manager {
  void GetAudioSessionControl();void GetSimpleAudioVolume();
  void GetSessionEnumerator(out Sessions sessions);
 }
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Sessions {
  void GetCount(out int count);
  void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)] out object session);
 }
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Control {
  void GetState(out int state);
  void GetDisplayName();void SetDisplayName();void GetIconPath();void SetIconPath();
  void GetGroupingParam();void SetGroupingParam();
  void RegisterAudioSessionNotification();void UnregisterAudioSessionNotification();
  void GetSessionIdentifier();void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
  [PreserveSig] int GetProcessId(out int pid);
  [PreserveSig] int IsSystemSoundsSession();
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface SimpleVolume {
  void SetMasterVolume(float level,ref Guid context);
  void GetMasterVolume(out float value);
 }
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface RenderDevices {
  void EnumAudioEndpoints();void GetDefaultAudioEndpoint();
  void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out AudioDevice device);
 }
 sealed class AppGain:IAppGain {
  static Guid source=new Guid("AA83424D-756B-4A75-B539-3BDA574A6A1C");
  object owner;
  SimpleVolume gain;
  public string Id {get;private set;}
  public AppGain(string id,object session){Id=id;owner=session;gain=(SimpleVolume)session;}
  public bool Active {get{int state;((Control)owner).GetState(out state);return state==1;}}
  public float Read(){float result;gain.GetMasterVolume(out result);return result;}
  public void Write(float value){gain.SetMasterVolume(value,ref source);}
  public void Dispose(){var item=owner;owner=null;gain=null;Release(item);}
 }
 internal static bool CanLower(int state,int pidResult,int pid,int own,int systemStatus){
  return state==1&&pidResult==0&&pid>0&&pid!=own&&systemStatus==1;
 }
 // Only current-user playback sessions on MAIN. Session identifiers are
 // transient lookup keys on this thread, never reported or written to disk.
 public static List<IAppGain> AppVolumes(string endpoint){
  var found=new List<IAppGain>();
  int own,desktop;
  using(var self=Process.GetCurrentProcess()){own=self.Id;desktop=self.SessionId;}
  RenderDevices devices=null;AudioDevice device=null;Sessions sessions=null;object manager=null;
  try{
   devices=(RenderDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.GetDevice(endpoint,out device);
   Guid iid=typeof(Manager).GUID;
   device.Activate(ref iid,23,IntPtr.Zero,out manager);
   ((Manager)manager).GetSessionEnumerator(out sessions);
   int count;sessions.GetCount(out count);
   for(int i=0;i<count;i++){
    object session=null;
    try{
     sessions.GetSession(i,out session);var control=(Control)session;
     int state,pid;control.GetState(out state);
     int result=control.GetProcessId(out pid);
     if(!CanLower(state,result,pid,own,control.IsSystemSoundsSession()))continue;
     using(var process=Process.GetProcessById(pid))if(process.SessionId!=desktop)continue;
     string key;control.GetSessionInstanceIdentifier(out key);
     if(string.IsNullOrEmpty(key))continue;
     found.Add(new AppGain(key,session));session=null;
    }catch(COMException){}catch(InvalidCastException){}catch(Win32Exception){}
     catch(ArgumentException){}catch(InvalidOperationException){}
    finally{Release(session);}
   }
   return found;
  }catch{foreach(var item in found)item.Dispose();throw;}
  finally{Release(sessions);Release(manager);Release(device);Release(devices);}
 }
 static void AddSources(Endpoint endpoint,int sessionId,HashSet<int> skip,SortedDictionary<int,string> result){
  Guid iid=typeof(Manager).GUID;
  object manager=null;Sessions sessions=null;
  try{
   ((AudioDevice)endpoint).Activate(ref iid,23,IntPtr.Zero,out manager);
   ((Manager)manager).GetSessionEnumerator(out sessions);
   int count;sessions.GetCount(out count);
   for(int i=0;i<count;i++){
    object session=null;
    try{
     sessions.GetSession(i,out session);
     Control control=(Control)session;
     int state,pid;control.GetState(out state);
     // A shared session (AUDCLNT_S_NO_SINGLE_PROCESS) has no reliable owner.
     if(state!=1||control.GetProcessId(out pid)!=0||pid<=0||skip.Contains(pid)||result.ContainsKey(pid))continue;
     using(var process=Process.GetProcessById(pid)){
      if(process.SessionId==sessionId)result.Add(pid,process.ProcessName);
     }
    }catch(COMException){}catch(InvalidCastException){}catch(Win32Exception){}
     catch(ArgumentException){}catch(InvalidOperationException){}
    finally{Release(session);}
   }
  }finally{Release(sessions);Release(manager);}
 }
 // A hardware Stereo Mix input can also pick up unrelated playback on its
 // paired output. Check before the test and periodically while sharing.
 public static void EnsureDedicated(string output){
  for(int role=0;role<3;role++)if(Config.Same(output,Audio.Default(role)))
   throw new InvalidOperationException("Voice chat needs an unused output. Select a different Windows playback device.");
  int self;
  using(var current=Process.GetCurrentProcess())self=current.Id;
  Devices devices=null;Endpoints all=null;
  try{
   devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.EnumAudioEndpoints(0,1,out all);uint count;all.GetCount(out count);
   for(uint i=0;i<count;i++){
    Endpoint endpoint=null;object manager=null;Sessions sessions=null;
    try{
     all.Item(i,out endpoint);string id;endpoint.GetId(out id);
     if(!Config.Same(output,id))continue;
     Guid iid=typeof(Manager).GUID;
     ((AudioDevice)endpoint).Activate(ref iid,23,IntPtr.Zero,out manager);
     ((Manager)manager).GetSessionEnumerator(out sessions);
     int n;sessions.GetCount(out n);
     for(int j=0;j<n;j++){
      object session=null;
      try{
       sessions.GetSession(j,out session);
       var control=(Control)session;
       int state,pid;control.GetState(out state);
       if(state==1&&(control.GetProcessId(out pid)!=0||pid!=self))
        throw new InvalidOperationException("Another app is using the voice chat output. Close it or choose Local only.");
      }finally{Release(session);}
     }
     return;
    }finally{Release(sessions);Release(manager);Release(endpoint);}
   }
   throw new InvalidOperationException("The selected voice chat output is no longer available.");
  }finally{Release(all);Release(devices);}
 }
 // Return only live render sessions, grouped by PID across all outputs.
 // This also finds voice apps routed to a non-default communications device.
 public static SortedDictionary<int,string> Sources(){
  var result=new SortedDictionary<int,string>();
  if(!Supported)return result;
  int sessionId;HashSet<int> skip;
  using(var self=Process.GetCurrentProcess()){sessionId=self.SessionId;skip=Ancestors(self.Id);}
  Devices devices=null;Endpoints all=null;
  try{
   devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.EnumAudioEndpoints(0,1,out all);uint count;all.GetCount(out count);
   for(uint i=0;i<count;i++){
    Endpoint endpoint=null;
    try{all.Item(i,out endpoint);AddSources(endpoint,sessionId,skip,result);}
    catch(COMException){}catch(InvalidCastException){}
    finally{Release(endpoint);}
   }
  }finally{Release(all);Release(devices);}
  return result;
 }

 // Include mode also captures descendants. Exclude our own launchers from
 // the picker to prevent a copy of the mixer output feeding back into itself.
 // PROCESSENTRY32W on x64. Only the process and parent IDs are read.
 [StructLayout(LayoutKind.Explicit,Size=568)]
 internal struct Entry {
  [FieldOffset(0)] public uint Size;
  [FieldOffset(8)] public int Id;
  [FieldOffset(32)] public int Parent;
 }
 [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
 [DllImport("kernel32.dll",ExactSpelling=true)]static extern bool Process32FirstW(IntPtr snapshot,ref Entry entry);
 [DllImport("kernel32.dll",ExactSpelling=true)]static extern bool Process32NextW(IntPtr snapshot,ref Entry entry);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 static HashSet<int> Ancestors(int id){
  var parents=new Dictionary<int,int>();
  IntPtr snapshot=CreateToolhelp32Snapshot(2,0);
  if(snapshot!=new IntPtr(-1)){
   try{
    Entry entry=new Entry{Size=(uint)Marshal.SizeOf(typeof(Entry))};
    if(Process32FirstW(snapshot,ref entry)){
     do{parents[entry.Id]=entry.Parent;}while(Process32NextW(snapshot,ref entry));
    }
   }finally{CloseHandle(snapshot);}
  }
  var skip=new HashSet<int>();
  while(id>0&&skip.Add(id)&&parents.TryGetValue(id,out id)){}
  return skip;
 }
}
