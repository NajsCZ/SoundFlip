// SPDX-License-Identifier: MIT
// Windows shared-mode audio. Each stream belongs to one MTA audio worker.
// All buffers presented to the mixer contain interleaved stereo floats at 48 kHz.
using System;
using System.Runtime.InteropServices;
using System.Threading;

[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient {
 [PreserveSig] int Initialize(int mode,uint flags,long duration,long periodicity,IntPtr format,IntPtr session);
 [PreserveSig] int GetBufferSize(out uint frames);
 [PreserveSig] int GetStreamLatency(out long latency);
 [PreserveSig] int GetCurrentPadding(out uint frames);
 [PreserveSig] int IsFormatSupported(int mode,IntPtr format,IntPtr closest);
 [PreserveSig] int GetMixFormat(out IntPtr format);
 [PreserveSig] int GetDevicePeriod(out long normal,out long minimum);
 [PreserveSig] int Start();
 [PreserveSig] int Stop();
 [PreserveSig] int Reset();
 [PreserveSig] int SetEventHandle(IntPtr handle);
 [PreserveSig] int GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)] out object service);
}

[StructLayout(LayoutKind.Sequential, Pack=2)]
internal struct SfWaveFormat {
 public ushort Tag, Channels;
 public uint SampleRate, ByteRate;
 public ushort Block, Bits, Extra;
 public SfWaveFormat(bool pcm,int channels){
  Tag=(ushort)(pcm?1:3);Channels=(ushort)channels;SampleRate=48000;
  Bits=(ushort)(pcm?16:32);Block=(ushort)(channels*Bits/8);ByteRate=SampleRate*Block;Extra=0;
 }
}

internal interface IAudioPipe : IDisposable {
 int BufferFrames {get;}
 bool Discontinuity {get;}
 int Read(float[] stereo);
 int Writable();
 void Write(float[] stereo,int frames);
 void Discard();
}
internal sealed class Wasapi : IAudioPipe {
 [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface DeviceList {
  [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out IntPtr items);
  [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out Device result);
  [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out Device result);
 }
 [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Device {
  [PreserveSig] int Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)] out object client);
 }
 [ComImport, Guid("1BE09788-6894-4089-8586-9A2A6C265AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Direction {
  [PreserveSig] int GetDataFlow(out int flow);
 }
 [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Capture {
  [PreserveSig] int GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr position,IntPtr ticks);
  [PreserveSig] int ReleaseBuffer(uint frames);
  [PreserveSig] int GetNextPacketSize(out uint frames);
 }
 [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Render {
  [PreserveSig] int GetBuffer(uint frames,out IntPtr data);
  [PreserveSig] int ReleaseBuffer(uint frames,uint flags);
 }
 const uint ConvertPcm=0x80000000,HighQuality=0x08000000,LoopbackFlag=0x20000,Notify=0x40000;
 const uint Gap=1,Silent=2;
 const int Empty=0x08890001,Unsupported=unchecked((int)0x88890008),Invalid=unchecked((int)0x80070057);
 static readonly Guid EnumeratorId=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
 readonly int owner=Thread.CurrentThread.ManagedThreadId;
 IAudioClient client;
 object service;
 Capture capture;
 Render render;
 AutoResetEvent signal;
 MirrorFormat mirror;
 bool started,disposed;
 int channels;
 short[] pcm;
 float[] scratch;
 int offset,remaining;
 public int BufferFrames {get;private set;}
 public bool Discontinuity {get;private set;}

 Wasapi(){}
 static void Check(int hr,string operation){
  if(hr>=0)return;
  string hint=hr==unchecked((int)0x80070005)?" Check microphone permissions in Windows Settings.":
   hr==unchecked((int)0x88890004)?" Reconnect the device and restart sharing.":
   hr==unchecked((int)0x8889000A)?" Close applications using the device in exclusive mode.":
   hr==Unsupported?" Try a 48 kHz format in Windows Sound settings.":"";
  throw new InvalidOperationException(operation+" failed (0x"+hr.ToString("X8")+")."+hint);
 }
 static void Release(object obj){
  if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);
 }
 static IAudioClient Activate(string id,bool input){
  if(String.IsNullOrWhiteSpace(id)||id.IndexOf('\0')!=-1)throw new ArgumentException("Select an audio device.");
  DeviceList list=null;Device device=null;object raw=null;
  try{
   list=(DeviceList)Activator.CreateInstance(Type.GetTypeFromCLSID(EnumeratorId));
   Check(list.GetDevice(id,out device),"Find the selected Windows audio device");
   int flow;Check(((Direction)device).GetDataFlow(out flow),"Confirm audio device direction");
   if(flow!=(input?1:0))throw new InvalidOperationException("The selected audio device has the wrong direction.");
   Guid iid=typeof(IAudioClient).GUID;
   Check(device.Activate(ref iid,23,IntPtr.Zero,out raw),input?"Open microphone":"Open audio output");
   var result=(IAudioClient)raw;raw=null;return result;
  }finally{Release(raw);Release(device);Release(list);}
 }
 public static Wasapi Microphone(string id){return Physical(id,true);}
 public static Wasapi Output(string id){return Physical(id,false);}
 int Initialize(uint flags,long duration,SfWaveFormat format){
  IntPtr wave=Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(SfWaveFormat)));
  try{
   Marshal.StructureToPtr(format,wave,false);
   return client.Initialize(0,flags,duration,0,wave,IntPtr.Zero);
  }finally{Marshal.FreeCoTaskMem(wave);}
 }
 static Wasapi Physical(string id,bool input){
  // Let Windows convert the device rate and channel layout. Retry with a
  // fresh client if the driver accepts a different 48 kHz sample type.
  var stream=new Wasapi();
  try{
   int hr=Unsupported;
   for(int attempt=0;attempt<(input?4:2);attempt++){
    stream.client=Activate(id,input);
    var format=new SfWaveFormat(input?attempt>=2:attempt==1,input&&attempt%2==0?1:2);
    hr=stream.Initialize(ConvertPcm|HighQuality,input?500000L:300000L,format);
    if(hr>=0){stream.Attach(input,format);return stream;}
    if(hr!=Unsupported&&hr!=Invalid)break;
    Release(stream.client);stream.client=null;
   }
   Check(hr,input?"Initialize microphone":"Initialize audio output");
   throw new InvalidOperationException("The selected audio format is unavailable.");
  }catch{stream.Dispose();throw;}
 }
 // Capture the exact selected render endpoint. Unlike process loopback this
 // includes our own playback on that endpoint. The caller must prevent echo.
 public static Wasapi Mirror(string id){
  var stream=new Wasapi();
  try{
   stream.client=Activate(id,false);
   IntPtr wave=IntPtr.Zero;
   try{
    Check(stream.client.GetMixFormat(out wave),"Read main headset format");
    stream.mirror=new MirrorFormat(wave);
    // Keep all extension fields (speaker mask, valid bits and subtype).
    // No activation by PID, conversion flags or event handle are required.
    Check(stream.client.Initialize(0,LoopbackFlag,500000L,0,wave,IntPtr.Zero),
      "Open main headset loopback");
   }finally{if(wave!=IntPtr.Zero)Marshal.FreeCoTaskMem(wave);}
   stream.Attach(true,new SfWaveFormat(false,2));return stream;
  }catch{stream.Dispose();throw;}
 }
 public static Wasapi Loopback(int targetPid,bool exclude){
  if(targetPid<=0)throw new ArgumentOutOfRangeException("targetPid");
  var stream=new Wasapi();
  try{
   stream.client=ProcessAudio.Activate(targetPid,exclude);
   // The process-loopback client need not implement GetMixFormat. Request
   // stereo PCM explicitly and supply the event required by the async graph.
   var format=new SfWaveFormat(true,2);
   Check(stream.Initialize(LoopbackFlag|Notify|ConvertPcm,0,format),
     "Initialize Windows application audio capture");
   stream.signal=new AutoResetEvent(false);
   Check(stream.client.SetEventHandle(stream.signal.SafeWaitHandle.DangerousGetHandle()),"Set audio capture notification");
   stream.Attach(true,format);return stream;
  }catch{stream.Dispose();throw;}
 }
 void Attach(bool input,SfWaveFormat format){
  uint length;
  Check(client.GetBufferSize(out length),"Get audio buffer size");
  if(length==0||length>480000)throw new InvalidOperationException("Invalid Windows audio buffer size.");
  BufferFrames=mirror==null?(int)length:mirror.Prepare((int)length);
  channels=format.Channels;
  if(format.Tag==1)pcm=new short[BufferFrames*channels];
  scratch=new float[BufferFrames*2];
  Guid iid=input?typeof(Capture).GUID:typeof(Render).GUID;
  Check(client.GetService(ref iid,out service),"Get audio stream");
  if(input){
   capture=(Capture)service;
   Check(client.Start(),"Start audio capture");started=true;
  }else render=(Render)service;
 }
 void Validate(bool input){
  if(disposed)throw new ObjectDisposedException("Wasapi");
  if(owner!=Thread.CurrentThread.ManagedThreadId)throw new InvalidOperationException("Use each audio stream on its owning thread.");
  if(input?capture==null:render==null)throw new InvalidOperationException("Incorrect audio stream direction.");
 }
 static float Clip(float sample){
  return float.IsNaN(sample)||float.IsInfinity(sample)?0f:sample>1?1f:sample< -1?-1f:sample;
 }
 // Release each complete native packet immediately. A partial application
 // read leaves its remainder in scratch, never in the WASAPI buffer.
 bool Packet(bool discard){
  uint got,flags;IntPtr data;
  int hr=capture.GetBuffer(out data,out got,out flags,IntPtr.Zero,IntPtr.Zero);
  Check(hr,"Read captured audio");
  if(hr==Empty||got==0)return false;
  if(mirror!=null&&!discard){
   bool silent=(flags&Silent)!=0;
   // Only copy while locked. Downmix and resample after releasing the packet.
   try{mirror.CopyPacket(data,got,silent);}
   finally{Check(capture.ReleaseBuffer(got),"Release headset audio");}
   if((flags&Gap)!=0){Discontinuity=true;mirror.ResetHistory();}
   offset=0;remaining=mirror.ConvertPacket(scratch,(int)got,silent);
   return true; // One high-rate packet can contain less than one output frame.
  }
  try{
   if(discard)return true;
   if(got>BufferFrames)throw new InvalidOperationException("Invalid Windows capture packet size.");
   int n=(int)got;
   if((flags&Gap)!=0)Discontinuity=true;
   if((flags&Silent)!=0)Array.Clear(scratch,0,n*2);
   else{
    if(data==IntPtr.Zero)throw new InvalidOperationException("Missing audio capture data.");
    if(pcm==null)Marshal.Copy(data,scratch,0,n*channels);
    else Marshal.Copy(data,pcm,0,n*channels);
    // Expand mono backwards in place. Clamp floating-point input from
    // external sources so an invalid sample cannot poison a whole mix.
    for(int k=n*channels-1;k>=0;k--){
     float sample=pcm==null?Clip(scratch[k]):pcm[k]*(1.0f/32768);
     if(channels==1)scratch[2*k]=scratch[2*k+1]=sample;
     else scratch[k]=sample;
    }
   }
   offset=0;remaining=n;return true;
  }finally{Check(capture.ReleaseBuffer(got),"Release captured audio");}
 }
 public int Read(float[] stereo){
  Validate(true);
  if(stereo==null)throw new ArgumentNullException("stereo");
  int want=stereo.Length/2,done=0;
  Discontinuity=false;
  while(done<want){
   if(remaining==0&&!Packet(false))break;
   int count=Math.Min(want-done,remaining);
   Array.Copy(scratch,offset*2,stereo,done*2,count*2);
   done+=count;offset+=count;remaining-=count;
  }
  return done;
 }
 public void Discard(){
  Validate(true);
  remaining=offset=0;
  Array.Clear(scratch,0,scratch.Length);
  if(mirror!=null)mirror.Clear();
  if(pcm!=null)Array.Clear(pcm,0,pcm.Length);
  for(int n=0;n<128;n++)if(!Packet(true))return;
  throw new InvalidOperationException("A capture stream did not drain.");
 }
 public int Writable(){
  Validate(false);
  uint padding;
  Check(client.GetCurrentPadding(out padding),"Check audio output capacity");
  if(padding>BufferFrames)throw new InvalidOperationException("Invalid Windows output padding.");
  return BufferFrames-(int)padding;
 }
 public void Write(float[] stereo,int frames){
  Validate(false);
  if(stereo==null)throw new ArgumentNullException("stereo");
  if(frames<0||frames>BufferFrames||frames>stereo.Length/2)throw new ArgumentOutOfRangeException("frames");
  if(frames==0)return;
  int samples=frames*2;
  for(int i=0;i<samples;i++){
   float sample=Clip(stereo[i]);
   if(pcm==null)scratch[i]=sample;
   else pcm[i]=(short)(sample*(sample<0?32768:32767));
  }
  IntPtr data;
  Check(render.GetBuffer((uint)frames,out data),"Acquire audio output buffer");
  bool filled=false;
  try{
   if(data==IntPtr.Zero)throw new InvalidOperationException("Missing audio output buffer.");
   if(pcm==null)Marshal.Copy(scratch,0,data,samples);
   else Marshal.Copy(pcm,0,data,samples);
   filled=true;
  }finally{Check(render.ReleaseBuffer((uint)frames,filled?0:Silent),"Release audio output buffer");}
  if(!started){Check(client.Start(),"Start audio output");started=true;}
 }
 public void Dispose(){
  if(disposed)return;
  if(owner!=Thread.CurrentThread.ManagedThreadId)throw new InvalidOperationException("Close audio on its owning thread.");
  disposed=true;
  try{if(started)client.Stop();}
  finally{
   capture=null;render=null;
   try{Release(service);}finally{
    try{Release(client);}finally{
     if(signal!=null)signal.Dispose();
     if(mirror!=null)mirror.Clear();
     if(scratch!=null)Array.Clear(scratch,0,scratch.Length);
     if(pcm!=null)Array.Clear(pcm,0,pcm.Length);
    }
   }
  }
 }
}
