// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Persistent preferences never arm a microphone or automatically start sharing.
sealed class SharedSettings {
 public string[] Phones={"",""}, Mics={"",""};
 public int[] Volume={65,60}, Gain={100,100};
 public int Duck;
 public bool[] Auto={false,false}, Mic={false,false};
 public bool Talk=true,SendVoice,UseWindowsMic;
 public Bridge Voice;
 public const int PartnerOnly=-1,MirrorMain=-2;
 public const string MirrorName="Mirror main headset";
 public int GuestPid=0;
 public string GuestName="All PC sound";
 public long GuestStarted=0;
 public string MicState(int slot){return !Mic[slot]?"Mic off":Auto[slot]?"Voice":"Mic on";}
 public void Disarm(){Mic[0]=Mic[1]=false;SendVoice=UseWindowsMic=false;}
 public static bool Virtual(string name){
  return Bridge.IsReturn(name)||Regex.IsMatch(name??"", @"virtual audio cable|soundflip (mic|send)|cable([ -]?[abcd])? (input|output)|voice\s*meeter|vb[- ]?audio|cable (input|output)|stereo mix|směšovač stereo|stereofonní směšovač|what u hear|waveout mix|stereomix",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 public static string ModelId(string s){
  var rx=Detector.ForEndpoint(s);
  return rx==null?"":rx.Id;
 }
 public static string MicFor(Headset h,IDictionary<string,string> mics){
  if(h.Sensor=="")return "";
  string result="";
  foreach(var pair in mics){
   if(Virtual(pair.Value)||!Config.Same(ModelId(pair.Value),h.Sensor))continue;
   if(result!="")return ""; // Chat and game endpoints require an explicit choice.
   result=pair.Key;
  }
  return result;
 }
 public void Select(int slot,Headset h,IDictionary<string,string> mics){
  if(h.Id==""||Config.Same(h.Id,Phones[1-slot]))return;
  Phones[slot]=h.Id;Mic[slot]=false;Mics[slot]=MicFor(h,mics);
  if(Config.Same(Mics[slot],Mics[1-slot]))Mics[slot]="";
 }
 public Headset GetHead(Config c,int slot){
  return c.Heads.Find(h=>h.Id!=""&&Config.Same(Phones[slot],h.Id));
 }
 public void Populate(Config c,IDictionary<string,string> inputs){
  for(int i=0;i<2;i++)if(GetHead(c,i)==null){
   Phones[i]="";Mics[i]="";Mic[i]=false;
  }
  for(int i=0;i<2;i++){
   if(Phones[i]!="")continue;
   foreach(var h in c.Heads)if(h.Id!=""&&!Virtual(h.Name)&&!Config.Same(h.Id,Phones[1-i])){
    Select(i,h,inputs);break;
   }
  }
 }
 public void Save(string path){
  var data=new List<string>{"SoundFlip Native 1",Talk?"1":"0"};
  for(int i=0;i<2;i++)data.AddRange(new[]{Phones[i],Mics[i],Volume[i].ToString(),Gain[i].ToString()});
  File.WriteAllLines(path+".new",data);
  if(File.Exists(path))File.Replace(path+".new",path,null);else File.Move(path+".new",path);
  // Keep the 10-line profile readable for older versions.
  string opt=path+".duck";
  if(Duck<=0){File.Delete(opt);return;}
  string amount=Math.Min(100,Duck).ToString();
  if(File.Exists(opt)&&File.ReadAllText(opt)==amount)return;
  File.WriteAllText(opt+".new",amount);
  if(File.Exists(opt))File.Replace(opt+".new",opt,null);else File.Move(opt+".new",opt);
 }
 public static SharedSettings Load(string path){
  var s=new SharedSettings();
  if(!File.Exists(path))return s;
  var lines=File.ReadAllLines(path);
  if(lines.Length!=10||lines[0]!="SoundFlip Native 1")return s;
  s.Talk=lines[1]=="1";
  for(int i=0;i<2;i++){
   int j=2+i*4,v;
   s.Phones[i]=lines[j];s.Mics[i]=lines[j+1];
   if(int.TryParse(lines[j+3],out v))s.Gain[i]=Math.Max(0,Math.Min(150,v));
   if(int.TryParse(lines[j+2],out v))s.Volume[i]=Math.Max(0,Math.Min(100,v));
  }
  if(Config.Same(s.Phones[0],s.Phones[1])||(s.Mics[0]!=""&&Config.Same(s.Mics[0],s.Mics[1])))return new SharedSettings();
  try{
   var opt=new FileInfo(path+".duck");int value;
   if(opt.Exists&&opt.Length<=12&&int.TryParse(File.ReadAllText(opt.FullName),out value)&&value>0&&value<=100)s.Duck=value;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return s;
 }
 public string Validate(Config c){
  if(!c.Pair||GetHead(c,0)==null||GetHead(c,1)==null||Config.Same(Phones[0],Phones[1]))
   return "Choose two different headsets and speakers on Home first.";
  for(int i=0;i<2;i++){
   if(Mic[i]&&Mics[i]=="")return "Choose a microphone for headset "+(i+1)+" or turn its mic off.";
   if(Virtual(GetHead(c,i).Name))return "Choose physical headphones in Devices.";
  }
  if(Voice!=null&&(c.Taken(Voice.Output,null)||!Voice.Compatible(this,c.Speakers.Id)))return "Choose a separate audio path for voice chat.";
  if(Virtual(c.Speakers.Name))return "Choose actual speakers in Devices.";
  if(Mics[0]!=""&&Config.Same(Mics[0],Mics[1]))return "Choose two different microphones.";
  return null;
 }
}

sealed class SharedLevels {
 public readonly bool First,Second,Speakers,Mic1,Mic2,Talk,Send,Auto1,Auto2;
 public readonly int Vol1,Vol2,Gain1,Gain2,Duck;
 // This immutable fallback allows only the PC copy. A separate local-only
 // snapshot can briefly retain existing streams for the approved G935 pair.
 public readonly SharedLevels PlaybackOnly;
 public readonly bool ExtendedCheck,ContinueOnly;
 public readonly int EligibleMics;
 SharedLevels(int volume){First=Second=true;Vol2=volume;}
 SharedLevels(SharedLevels level,int mask){
  First=Second=Talk=ContinueOnly=true;
  Duck=level.Duck;
  Vol1=level.Vol1;Vol2=level.Vol2;Gain1=level.Gain1;Gain2=level.Gain2;
  Mic1=(mask&1)!=0;Mic2=(mask&2)!=0;
 }
 internal SharedLevels ContinueLocal(int alreadyOpen){
  int mask=alreadyOpen&EligibleMics;
  return mask==0?PlaybackOnly:new SharedLevels(this,mask);
 }
 public SharedLevels(SharedSettings s,string a,string b,bool hold=false,bool extended=false,bool approvedLocal=false){
  First=a=="On";Second=b=="On";Speakers=a=="Off"&&b=="Off";
  Duck=Math.Max(0,Math.Min(100,s.Duck));
  Mic1=First&&s.Mic[0]&&s.Gain[0]>0;Mic2=Second&&s.Mic[1]&&s.Gain[1]>0;
  Talk=s.Talk;Send=s.SendVoice&&s.Voice!=null;
  Auto1=s.Auto[0];Auto2=s.Auto[1];
  Vol1=s.Volume[0];Vol2=s.Volume[1];Gain1=s.Gain[0];Gain2=s.Gain[1];
  if((hold&&(a=="Checking"||b=="Checking")&&(First||a=="Checking")&&(Second||b=="Checking"))||
     (extended&&a=="Off"&&b=="Checking")){
   ExtendedCheck=extended;PlaybackOnly=new SharedLevels(Vol2);
   if(approvedLocal&&hold&&First!=Second&&Talk&&!Send&&s.Voice==null&&!s.UseWindowsMic)
    EligibleMics=(Gain1>0&&Vol2>0?1:0)|(Gain2>0&&Vol1>0?2:0);
  }
 }
}

// IDs are fixed per session. A recycled PID must never broaden the capture scope.
sealed class SharedDevices {
 public readonly string[] Phones,Mics;
 public readonly string Speakers;
 public readonly int GuestPid;
 public readonly long GuestStarted;
 public readonly Bridge Voice;
 public readonly bool UseWindowsMic;
 public SharedDevices(SharedSettings s,string speakers){
  Phones=(string[])s.Phones.Clone();Mics=(string[])s.Mics.Clone();Speakers=speakers;
  GuestPid=s.GuestPid;GuestStarted=s.GuestStarted;Voice=s.Voice;UseWindowsMic=s.UseWindowsMic;
 }
 public static string Physical(IDictionary<string,string> devices,string id,string kind){
  string name;
  if(string.IsNullOrEmpty(id)||!devices.TryGetValue(id,out name))
   throw new InvalidOperationException(kind+" is offline. Connect it and try again.");
  if(SharedSettings.Virtual(name)||string.IsNullOrWhiteSpace(name))
   throw new InvalidOperationException(kind+" must be a physical audio device.");
  return name;
 }
}

sealed class Bridge {
 public readonly string Output,Input,Label,Source;
 public readonly bool Analog;
 public Bridge(string to,string from,string label,string source,bool analog){
  Output=to;Input=from;Label=label;Source=source;Analog=analog;
 }
 public bool Compatible(SharedSettings settings,string speaker){
  return !String.IsNullOrEmpty(Output)&&!String.IsNullOrEmpty(Input)&&
   !Config.Same(Output,speaker)&&!Config.Same(Output,settings.Phones[0])&&!Config.Same(Output,settings.Phones[1])&&
   !Config.Same(Input,settings.Mics[0])&&!Config.Same(Input,settings.Mics[1]);
 }
 static bool Has(string value,string pattern){
  return Regex.IsMatch(value??"",pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 public static bool IsReturn(string name){
  return Has(name,@"stereo[ -]?mix|mix(age)? st[eé]r[eé]o|směšovač|směšování stereo|stereo směs|was sie hören|what (u|you) hear|wave[ -]?out mix|mixed output|loop[ -]?back|miks stereo|stereo miks|stereo mixáž|stereofonn[ií] mix|stereomix|stereo-mix|stereo směšování");
 }
 public static bool IsLine(string name){
  return Has(name,@"\bline[ -]?in\b|line input|linkov[ýy] vstup|vstup linky|liniov[ýy] vstup|line-eingang|wejście liniowe|entrée ligne");
 }
 public static List<Bridge> Find(SharedSettings s,string speaker,IDictionary<string,string> outputs,IDictionary<string,string> inputs){
  var list=new List<Bridge>();
  foreach(var i in inputs)foreach(var o in outputs){
   bool cable=Has(i.Value,@"\bcable([ -]?[abcd])? output\b|virtual audio cable|soundflip mic")&&
              Has(o.Value,@"\bcable([ -]?[abcd])? input\b|virtual audio cable|soundflip send");
   bool analog=(IsReturn(i.Value)||IsLine(i.Value))&&!SharedSettings.Virtual(o.Value)&&
      !Has(o.Value,@"headphones|headset|sluchátka|hands.free|display audio|hdmi|digital|s/pdif|nvidia|monitor|bluetooth")&&Detector.ForEndpoint(o.Value)==null;
   if(!analog&&!cable)continue;
   if(cable){
    string which=@"(?i)\bcable[ -]?([abcd])? (?:input|output)\b";
    if(!Config.Same(Regex.Match(i.Value,which).Groups[1].Value,Regex.Match(o.Value,which).Groups[1].Value))continue;
   }
   var item=new Bridge(o.Key,i.Key,i.Value,o.Value,analog);
   if(item.Compatible(s,speaker))list.Add(item);
  }
  list.Sort((a,b)=>a.Analog.CompareTo(b.Analog));
  return list;
 }
}
