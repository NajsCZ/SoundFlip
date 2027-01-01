// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
 void EnumAudioEndpoints(int flow, uint mask, out Endpoints endpoints);
 void GetDefaultAudioEndpoint(int flow,int role,out Endpoint endpoint);
}
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Endpoints {
 void GetCount(out uint count);
 void Item(uint index,out Endpoint endpoint);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Endpoint {
 void Activate();
 void OpenPropertyStore(int mode, out Props props);
 void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
}
[StructLayout(LayoutKind.Sequential)] struct Key { public Guid fmt;public uint id; }
[StructLayout(LayoutKind.Explicit,Size=24)]struct Variant {
 [FieldOffset(0)]public ushort type;
 [FieldOffset(8)]public IntPtr data;
}
[ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Props {
 void GetCount();void GetAt();void GetValue(ref Key key,out Variant value);
}
[ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Policy {
 void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J();
 [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,int role);
}
class Audio {
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref Variant value);
 static void Free(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 static string Friendly(Endpoint dev){
  Props store=null;
  try{
   dev.OpenPropertyStore(0,out store);
   Key key=new Key{fmt=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),id=14};
   Variant v;
   store.GetValue(ref key,out v);
   try{return v.type==31?Marshal.PtrToStringUni(v.data):null;}
   finally{PropVariantClear(ref v);}
  }finally{Free(store);}
 }
 public static SortedDictionary<string,string> Scan(int flow=0){
  var outputs=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  Devices devices=null;Endpoints all=null;
  try{
   devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.EnumAudioEndpoints(flow,1,out all);uint count;all.GetCount(out count);
   for(uint i=0;i<count;i++){
    Endpoint dev=null;
    try{
     all.Item(i,out dev);string id;dev.GetId(out id);string name=null;
     try{name=Friendly(dev);}catch(COMException){}
     outputs[id]=String.IsNullOrWhiteSpace(name)?id:name;
    }finally{Free(dev);}
   }
   return outputs;
  }finally{Free(all);Free(devices);}
 }
 public static string Default(int role,int flow=0){
  Devices devices=null;Endpoint dev=null;
  try{
   devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.GetDefaultAudioEndpoint(flow,role,out dev);
   string id;dev.GetId(out id);return id;
  }finally{Free(dev);Free(devices);}
 }
 public static void SetRole(string id,int role){
  if(role<0||role>2)throw new ArgumentOutOfRangeException("role");
  var p=(Policy)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")));
  try{Marshal.ThrowExceptionForHR(p.SetDefaultEndpoint(id,role));}finally{Free(p);}
 }
 public static void Set(string id,bool includeCalls,Action<Exception> onCallError){
  ApplyChangedRoles(id,role=>Default(role),SetRole,includeCalls,onCallError);
 }
 internal static void ApplyChangedRoles(string id,Func<int,string> current,Action<string,int> set,
   bool includeCalls=false,Action<Exception> onCallError=null){
  // Re-read each role after earlier writes. Windows can link defaults and
  // re-selecting a live USB endpoint can interrupt some drivers.
  for(int role=0;role<2;role++){
   string before=null;
   try{before=current(role);}catch(COMException){}
   if(!Config.Same(id,before))set(id,role);
  }
  if(!includeCalls)return;
  // Only eRender. A failed communications change must never restart the
  // router or cause repeated writes to an otherwise working music output.
  try{
   if(!Config.Same(id,current(2)))set(id,2);
  }catch(Exception e){
   if(onCallError==null)throw;
   onCallError(e);
  }
 }
}
class Choice {
 public string Id="", Name="";
 public bool Locked;
 public bool Choose(string id,string name){
  if(Locked||String.IsNullOrWhiteSpace(id))return false;
  Id=id;Name=name;return true;
 }
 public bool Present(IDictionary<string,string> devices){
  string label;
  if(Id==""||!devices.TryGetValue(Id,out label))return false;
  if(!Locked||Name=="")Name=label;
  return true;
 }
}
// Keep older profile files readable by 3.0.0. Only an explicit, intact
// opt-in authorizes the separate Windows communications playback role.
static class CallPreference {
 const string ChoiceText="SoundFlip 1 / Include communications playback";
 public static bool Load(string path){
  try{return File.Exists(path)&&File.ReadAllText(path)==ChoiceText;}
  catch(Exception){return false;}
 }
 public static void Save(string path,bool enabled){
  if(!enabled){File.Delete(path);return;}
  string tmp=path+".new";
  File.WriteAllText(tmp,ChoiceText);
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 }
}
// A profile pairs one Windows playback endpoint with its own power detector.
// An empty Sensor means Windows device availability, not a missing USB receiver.
sealed class Headset : Choice {
 public string Sensor="", SensorName="";
 public string DisplayName {get{return Sensor!=""&&SensorName!=""?SensorName:Name;}}
 public string FriendlyName {get{
  var detected=Detector.ForEndpoint(Name);
  return detected!=null&&Config.Same(Sensor,detected.Id)?detected.Name:Name;
 }}
 public void SetReceiver(Receiver rx){
  // Distinguish an intentional Windows selection from 2.2.0's empty fallback.
  Sensor=rx==null?"":rx.Id; SensorName=rx==null?"Windows":rx.Name;
 }
}

class Config {
 const string Header="SoundFlip Headsets 1";
 public readonly List<Headset> Heads=new List<Headset>{new Headset()};
 public Choice Speakers=new Choice();
 public int Selected;
 public Headset Head {get{return Heads[Selected];}}
 public bool Enabled;
 public static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 public bool Pair {get{
  if(Speakers.Id=="")return false;
  foreach(var h in Heads)if(h.Id==""||Same(h.Id,Speakers.Id))return false;
  return true;
 }}
 public bool Taken(string id,Choice except){
  return (Speakers!=except&&Same(Speakers.Id,id))||Heads.Exists(h=>h!=except&&Same(h.Id,id));
 }
 public bool SensorTaken(string sensor,Headset except){
  return sensor!=""&&Heads.Exists(h=>h!=except&&Same(h.Sensor,sensor));
 }
 public List<Receiver> AvailableReceivers(IEnumerable<Receiver> found,bool add){
  var available=new List<Receiver>();
  foreach(var rx in found)if(!SensorTaken(rx.Id,add?null:Head))available.Add(rx);
  return available;
 }
 public bool ChooseHead(string id,string name,bool add,Receiver manual=null){
  bool append=add&&Head.Id!="";
  var target=append?new Headset():Head;
  var receiver=manual??Detector.ForEndpoint(name);
  if(target.Locked||Taken(id,target)||(receiver!=null&&SensorTaken(receiver.Id,target)))return false;
  if(!target.Choose(id,name))return false;
  target.SetReceiver(receiver);
  if(append){Heads.Add(target);Selected=Heads.Count-1;}
  if(!append)Enabled=false;
  return true;
 }
 public bool RemoveSelected(){
  if(Head.Locked||Head.Id=="")return false;
  Heads.RemoveAt(Selected);
  if(Heads.Count==0)Heads.Add(new Headset());
  Selected=Math.Min(Selected,Heads.Count-1);Enabled=false;
  return true;
 }
 public static Config Load(string[] lines){
  var s=new Config();
  if(lines.Length>0&&lines[0]==Header){
   if(lines.Length<11||(lines.Length-6)%5!=0)throw new InvalidDataException("Incomplete headset settings.");
   s.Speakers.Id=lines[1];s.Speakers.Name=lines[2];s.Speakers.Locked=lines[3]=="1"&&lines[1]!="";
   s.Heads.Clear();
   for(int i=6;i<lines.Length;i+=5){
    var h=new Headset{Id=lines[i],Name=lines[i+1],Locked=lines[i+2]=="1"&&lines[i]!="",
     Sensor=lines[i+3],SensorName=lines[i+4]};
    if((h.Id!=""&&s.Taken(h.Id,null))||s.SensorTaken(h.Sensor,null)||(h.Id==""&&lines.Length>11))
     throw new InvalidDataException("Duplicate or incomplete headset settings.");
    s.Heads.Add(h);
   }
   // Repair only the missing G935/G933s mapping from 2.2.0, before the first
   // poll. An explicit receiver, another profile's USB ID and all locks win.
   foreach(var h in s.Heads){
    if(h.Id==""||h.Sensor!=""||h.SensorName!=""||!Detector.IsG935Alias(h.Name))continue;
    var rx=Detector.ForEndpoint(h.Name);
    if(rx!=null&&rx.Id==Detector.G935&&!s.SensorTaken(rx.Id,h))h.SetReceiver(rx);
   }
   int index;
   if(int.TryParse(lines[5],out index)&&index>=0&&index<s.Heads.Count)s.Selected=index;
   s.Enabled=s.Pair&&lines[4]=="1";
   return s;
  }
  // Import pre-2.2 settings once. The old file is kept for rollback.
  if(lines.Length!=3&&lines.Length!=5&&lines.Length!=9)return s;
  s.Head.Id=lines[0];s.Speakers.Id=lines[1];
  if(lines.Length>=5){s.Head.Name=lines[3];s.Speakers.Name=lines[4];}
  if(s.Head.Id!=""&&Same(s.Head.Id,s.Speakers.Id))s.Speakers=new Choice();
  s.Enabled=s.Pair&&lines[2]=="1";
  var recognized=Detector.ForEndpoint(s.Head.Name);
  if(lines.Length==9){
   s.Head.Locked=lines[5]=="1"&&s.Head.Id!="";
   s.Speakers.Locked=lines[6]=="1"&&s.Speakers.Id!="";
   s.Head.Sensor=lines[7];s.Head.SensorName=lines[8];
   // 2.1.3 cleared the selected receiver when replacing a G522 with a G935.
   if(recognized!=null&&(Same(s.Head.Sensor,recognized.Id)||
     (recognized.Id==Detector.G935&&(s.Head.Sensor==""||Same(s.Head.Sensor,Detector.G522)))))
    s.Head.SetReceiver(recognized);
  }else if(s.Head.Id!=""){
   s.Head.Locked=true;s.Speakers.Locked=s.Speakers.Id!="";
   s.Head.SetReceiver(recognized??new Receiver(Detector.G522,"Logitech G522 LIGHTSPEED"));
  }
  return s;
 }
 public string[] Lines(){
  var a=new List<string>{Header,Speakers.Id,Speakers.Name,Speakers.Locked?"1":"0",Enabled?"1":"0",Selected.ToString()};
  foreach(var h in Heads)a.AddRange(new[]{h.Id,h.Name,h.Locked?"1":"0",h.Sensor,h.SensorName});
  for(int i=0;i<a.Count;i++)a[i]=(a[i]??"").Replace('\r',' ').Replace('\n',' ');
  return a.ToArray();
 }
 public void Save(string path){
  string temp=path+".new";
  File.WriteAllLines(temp,Lines());
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
}

// A different power history for every headset prevents a powered-off USB
// dongle from winning priority just because Windows still lists its endpoint.
class Router {
 // HeadsetControl's G935 "false" can also mean a lost battery reply.
 // Require independent readings AND real elapsed time, even at sign-in.
 internal const int G935WindowMs=4000,G935MinMisses=4;
 readonly Func<long> time;
 public Router():this(null){}
 internal Router(Func<long> clock){
  if(clock==null){
   var timer=System.Diagnostics.Stopwatch.StartNew();
   clock=()=>timer.ElapsedMilliseconds;
  }
  time=clock;
 }
 sealed class Link {
  public int Misses;
  public bool On,Present,Hold,Unplugged,SlowCheck;
  public long Since,FirstNo,LastNo;
  public string Sensor,Id,State;
 }
 readonly Dictionary<Headset,Link> links=new Dictionary<Headset,Link>();
 long cycle;
 string applied="";
 bool previouslySpeakers;
 public Headset Active {get;private set;}
 public int Connected {get;private set;}
 public bool Confirming {get;private set;}
 public bool CheckingG935 {get;private set;}
 public string G935Check {get;private set;}
 public void Reset(){links.Clear();Invalidate();}
 public void Invalidate(){applied="";Active=null;Connected=0;Confirming=CheckingG935=false;G935Check="";}
 // Hand off only to a confirmed single headset, or to speakers when every
 // saved headset is definitely off. Otherwise defer to the next full scan.
 public void Handoff(Config cfg,Action<string> apply){
  string id=null;
  if(cfg.Enabled&&cfg.Pair&&!Confirming){
   if(Connected==1&&Active!=null&&State(Active)=="On")id=Active.Id;
   else if(previouslySpeakers&&cfg.Heads.TrueForAll(h=>State(h)=="Off"))id=cfg.Speakers.Id;
  }
  Invalidate();
  if(id!=null){apply(id);applied=id;}
 }
 public string State(Headset h){
  Link l;return links.TryGetValue(h,out l)&&l.Id==h.Id&&l.Sensor==h.Sensor?l.State:"Checking";
 }
 // Only established streams can bridge missed USB readings. There is
 // no audio grace for a missing Windows endpoint or a removed receiver.
 public bool CanHold(Headset first,Headset second){
  Link a,b;
  if(first==null||second==null||first==second||!links.TryGetValue(first,out a)||!links.TryGetValue(second,out b))return false;
  if(!a.Present||!b.Present||!a.On||!b.On||(!a.Hold&&!b.Hold))return false;
  return (a.Hold||State(first)=="On")&&(b.Hold||State(second)=="On")&&
    a.Sensor==first.Sensor&&b.Sensor==second.Sensor&&a.Id==first.Id&&b.Id==second.Id;
 }
 // Manual sharing can already be sending PC audio to GUEST alone.
 // This never authorizes a new stream or a microphone.
 public bool CanExtend(Headset first,Headset second,bool manual){
  Link a,b;
  if(first==null||second==null||first==second||!links.TryGetValue(first,out a)||!links.TryGetValue(second,out b))return false;
  if(!a.Present||!b.Present||a.Sensor!=first.Sensor||b.Sensor!=second.Sensor||a.Id!=first.Id||b.Id!=second.Id)return false;
  if(!(a.SlowCheck&&a.Hold||b.SlowCheck&&b.Hold))return false;
  return CanHold(first,second)||(manual&&a.State=="Off"&&b.Hold&&b.SlowCheck&&b.On);
 }
 bool ConfirmNegative(Link l,bool unplugged,long now){
  bool g935=Config.Same(l.Sensor,Detector.G935);
  if(l.State=="Off"&&!l.On)return true;
  // Don't mix a missing receiver and an ambiguous wireless reply, or
  // join separate series of readings across a long stall or sleep.
  if(l.Misses==0||l.Unplugged!=unplugged||now<l.LastNo||now-l.LastNo>5000){
   l.FirstNo=now;l.Misses=0;
  }
  l.LastNo=now;l.Unplugged=unplugged;
  if(l.Misses<1000)l.Misses++;
  if(!g935||unplugged)return l.Misses>=2;
  long elapsed=now-l.FirstNo;
  bool done=l.Misses>=G935MinMisses&&elapsed>=G935WindowMs;
  G935Check="USB G935: "+l.Misses+" negative readings in "+elapsed+" ms"+(done?" (off confirmed)":" (waiting)");
  CheckingG935=l.SlowCheck=!done;
  return done;
 }
 public string Evaluate(Config cfg,IDictionary<string,string> devices,
                        IDictionary<string,string> readings,Action<string> apply){
  foreach(var key in new List<Headset>(links.Keys))if(!cfg.Heads.Contains(key))links.Remove(key);
  bool speakers=cfg.Speakers.Present(devices);
  if(previouslySpeakers!=speakers&&(speakers||applied==cfg.Speakers.Id))applied="";
  previouslySpeakers=speakers;
  cycle++;Active=null;Connected=0;Confirming=CheckingG935=false;G935Check="";
  long now=time();
  if(!cfg.Pair){Reset();return "setup";}
  bool unknown=false,missing=false;
  long newest=0;
  foreach(var head in cfg.Heads){
   Link l;
   if(!links.TryGetValue(head,out l)||l.Id!=head.Id||l.Sensor!=head.Sensor){
    l=new Link{Sensor=head.Sensor,Id=head.Id};links[head]=l;
   }
   bool present=head.Present(devices);
   if(l.Present!=present&&(present||applied==head.Id))applied="";
   l.Present=present;
   string raw;
   if(head.Sensor=="")raw=present?"true":"false";
   else if(!readings.TryGetValue(head.Sensor,out raw))raw="";
   // A missing receiver counts as unplugged only if the Windows endpoint
   // has also disappeared. An isolated probe failure never enables speakers.
   bool unplugged=!present&&raw=="Waiting for receiver";
   bool continuing=l.Hold&&l.SlowCheck&&raw=="false"&&now>=l.LastNo&&now-l.LastNo<=5000;
   l.SlowCheck=false;
   l.Hold=present&&l.On&&(l.State=="On"||continuing)&&head.Sensor!=""&&raw!="true"&&raw!="Waiting for receiver";
   if(raw=="true"){
    l.Misses=0;
    if(!l.On){l.On=true;l.Since=cycle;}
    l.State=present?"On":"Waiting";
   }else if(raw=="false"||unplugged){
    if(ConfirmNegative(l,unplugged,now)){
     if(l.On&&applied==head.Id)applied="";
     l.On=l.Hold=false;l.State="Off";
    }else{
     l.State="Checking";Confirming=true;
    }
   }else if(l.Hold){
    // Unknown is never counted as a confirmed power-off.
    l.Misses=0;l.State="Checking";Confirming=true;
   }else{
    l.Misses=0;l.State="Unknown";unknown=true;
    continue;
   }
   if(!l.On)continue;
   if(!present){missing=true;continue;}
   Connected++;
   // Same-scan ties keep the first saved device, regardless of which one
   // the user is currently editing in the window.
   if(l.Since>newest){Active=head;newest=l.Since;}
  }
  if(Active==null){
   if(unknown)return "unknown";
   if(Confirming)return "checking";
   if(missing)return "waitHead";
  }
  if(!cfg.Enabled){applied="";return Active!=null?"testOn":"testOff";}
  if(Active==null&&!speakers)return "waitSpeakers";
  string target=Active==null?cfg.Speakers.Id:Active.Id;
  if(applied!=target){apply(target);applied=target;}
  return Active!=null?"head":"speakers";
 }
}

static class StartupChoice {
 public static bool IsCurrent(string saved,string path){
  return !String.IsNullOrWhiteSpace(path)&&String.Equals(saved,"\""+path+"\" /tray",StringComparison.OrdinalIgnoreCase);
 }
}
