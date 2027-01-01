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
 public static SortedDictionary<string,string> Scan(){
  var outputs=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  Devices devices=null;Endpoints all=null;
  try{
   devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.EnumAudioEndpoints(0,1,out all);uint count;all.GetCount(out count);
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
 public static void Set(string id){
  var p=(Policy)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")));
  try {for(int i=0;i<2;i++)Marshal.ThrowExceptionForHR(p.SetDefaultEndpoint(id,i));}
  finally{Free(p);}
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
class Config {
 public const string G522="046d:0b18";
 public Choice Head=new Choice(), Speakers=new Choice();
 public bool Enabled;
 public string Sensor="", SensorName="";
 public bool Pair {get{return Head.Id!=""&&Speakers.Id!=""&&!String.Equals(Head.Id,Speakers.Id,StringComparison.OrdinalIgnoreCase);}}
 public static Config Load(string[] lines){
  var s=new Config();
  if(lines.Length!=3&&lines.Length!=5&&lines.Length!=9)return s;
  s.Head.Id=lines[0];s.Speakers.Id=lines[1];s.Enabled=s.Pair&&lines[2]=="1";
  if(lines.Length>=5){s.Head.Name=lines[3];s.Speakers.Name=lines[4];}
  if(lines.Length==9){
   s.Head.Locked=lines[5]=="1"&&s.Head.Id!="";
   s.Speakers.Locked=lines[6]=="1"&&s.Speakers.Id!="";
   s.Sensor=lines[7];s.SensorName=lines[8];
  }else if(s.Head.Id!=""){
   s.Head.Locked=true;s.Speakers.Locked=s.Speakers.Id!="";
   s.Sensor=G522;s.SensorName="Logitech G522 LIGHTSPEED";
  }
  return s;
 }
 public string[] Lines(){
  string[] a={Head.Id,Speakers.Id,Enabled?"1":"0",Head.Name,Speakers.Name,Head.Locked?"1":"0",Speakers.Locked?"1":"0",Sensor,SensorName};
  for(int i=0;i<a.Length;i++)a[i]=(a[i]??"").Replace('\r',' ').Replace('\n',' ');
  return a;
 }
 public void Save(string path){
  string temp=path+".new";
  File.WriteAllLines(temp,Lines());
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
}
class Router {
 int misses;
 string applied="";
 bool previouslyHead,previouslySpeakers;
 public void Reset(){misses=0;applied="";}
 // A missing receiver or a failed probe is unknown, never a request to switch to speakers.
 public string Evaluate(Config cfg,IDictionary<string,string> devices,string raw,Action<string> apply){
  bool h=cfg.Head.Present(devices),s=cfg.Speakers.Present(devices);
  if(previouslyHead!=h||previouslySpeakers!=s)applied="";
  previouslyHead=h;previouslySpeakers=s;
  if(!cfg.Pair){Reset();return "setup";}
  if(cfg.Sensor=="")raw=h?"true":"false";
  if(raw!="false"&&raw!="true"){misses=0;return "unknown";}
  if(raw=="false"){if(misses<2)misses++;if(misses<2)return "checking";}else misses=0;
  bool useHead=raw=="true";
  var target=useHead?cfg.Head:cfg.Speakers;
  if(!cfg.Enabled){applied="";return useHead?"testOn":"testOff";}
  if(!(useHead?h:s)){applied="";return useHead?"waitHead":"waitSpeakers";}
  if(applied!=target.Id){apply(target.Id);applied=target.Id;}
  return useHead?"head":"speakers";
 }
}

static class StartupChoice {
 public static bool IsCurrent(string saved,string path){
  return !String.IsNullOrWhiteSpace(path)&&String.Equals(saved,"\""+path+"\" /tray",StringComparison.OrdinalIgnoreCase);
 }
}
