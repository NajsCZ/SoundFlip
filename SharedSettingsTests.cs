// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;

// Pure tests. No real mixer, recording device or Windows setting is opened.
static class SharedSettingsTests {
 static int checks;
 static void Check(bool ok,string label){
  if(!ok)throw new Exception("Shared settings: "+label);
  checks++;
 }
 static void Reject(Action action,string label){
  try{action();}catch(InvalidOperationException){checks++;return;}
  throw new Exception("Expected rejection: "+label);
 }
 static void Devices(){
  var outputs=new Dictionary<string,string>{{"a","G522"},{"b","G935"},{"s","Desktop speakers (USB)"},{"v","CABLE Input"},{"r","Speakers (Realtek Audio)"},{"v2","CABLE-A Input"},{"video","NVIDIA HDMI"}};
  var inputs=new Dictionary<string,string>{{"rec","Stereo Mix (Realtek Audio)"},{"v1","CABLE Output"},{"m","G935 microphone"},{"line","Line In (Realtek Audio)"}};
  var s=new SharedSettings{Phones=new[]{"a","b"},Mics=new[]{"m1","m"}};
  var pairs=Bridge.Find(s,"s",outputs,inputs);
  Check(pairs.Count==3,"Only spare candidates");
  Check(pairs.Exists(p=>p.Output=="v"&&p.Input=="v1")&&!pairs.Exists(p=>p.Output=="v2"),"Virtual cable channels match");
  Check(pairs.Exists(p=>p.Output=="r"&&p.Input=="rec"&&p.Analog),"Hardware Stereo Mix");
  Check(pairs.Exists(p=>p.Output=="r"&&p.Input=="line"),"Physical line cable");
  Check(!pairs.Exists(p=>p.Output=="s"||p.Output=="video"||p.Output=="a"||p.Output=="b"),"Exclude speakers and headsets");
  Check(SharedDevices.Physical(outputs,"s","Speakers")==outputs["s"],"Physical speakers");
  Reject(()=>SharedDevices.Physical(outputs,"x","Mic"),"Disconnected device");
  Reject(()=>SharedDevices.Physical(inputs,"rec","Mic"),"Loopback device");
  foreach(var name in new[]{"Voice Meeter Out B1","VB-Audio Virtual","CABLE Output","Stereo Mix","Směšovač stereo","What You Hear","Virtual Audio Cable","CABLE-B Output","Mixed Output"})
   Check(SharedSettings.Virtual(name),"Exclude "+name);
  Check(Bridge.Find(s,"s",new Dictionary<string,string>{{"s","Realtek Audio"}},inputs).Count==0,"No fallback to physical speaker");
  Check(!new Bridge("r","m","return","out",true).Compatible(s,"s"),"No loop through selected microphone");
  Check(SharedDesign.VolumeAt(108,150)==75&&SharedDesign.VolumeAt(-5,150)==0&&SharedDesign.VolumeAt(231,100)==100,"Sliders clamp");
 }
 static void Layout(){
  var design=new SharedDesign(new SharedSettings());
  var area=new System.Drawing.Rectangle(0,0,Design.Width,Design.Height);
  using(var image=new System.Drawing.Bitmap(area.Width,area.Height))
  using(var g=System.Drawing.Graphics.FromImage(image)){
   foreach(var tile in SharedDesign.Buttons){
    Check(area.Contains(tile.Value)&&!String.IsNullOrEmpty(design.Label(tile.Key)),"Accessible tile "+tile.Key);
    foreach(var peer in SharedDesign.Buttons)
     if(String.CompareOrdinal(peer.Key,tile.Key)>0)Check(!peer.Value.IntersectsWith(tile.Value),"Tiles overlap");
    design.PaintButton(g,tile.Key,true,true);
   }
   design.PaintScreen(g);
   var home=new Design();
   foreach(var area1 in Design.HomeAreas){
    Check(area.Contains(area1.Value)&&home.HomeLabel(area1.Key)!="","Home control "+area1.Key);
    foreach(var peer in Design.HomeAreas)
     if(String.CompareOrdinal(peer.Key,area1.Key)>0)Check(!peer.Value.IntersectsWith(area1.Value),"Home layout");
    foreach(var footer in Design.Areas)if(Design.Footer(footer.Key))
     Check(!footer.Value.IntersectsWith(area1.Value),"Home footer");
   }
   design.Mirroring=true;
   design.Power[0]=design.Power[1]="On";
   design.Options.Mic[0]=design.Options.Mic[1]=true;
   design.Options.Auto[1]=true;
   Check(design.Options.MicState(1)=="Voice"&&design.Live(0)&&design.Live(1),"G935 manual mirror with voice gate");
   Check(design.Label("talk")=="Hear each other"&&design.Label("vol0").Contains("Partner"),"Two-way manual controls");
   design.Automatic=true;
   Check(!design.ShowTile("mic1"),"Auto share alone does not display a live mic");
   design.AutoMics=true;
   Check(design.ShowTile("mic1")&&design.ShowTile("vol0")&&!design.ShowTile("send"),"Two-way local controls");
   design.Options.Gain[1]=0;
   Check(!design.Live(1)&&design.Live(0)&&design.MicInfo().StartsWith("Guest microphone muted"),"G935 only mute");
   design.Options.Gain[1]=100;
   design.Issues[1]="Offline";
   Check(!design.Live(1)&&design.Live(0)&&design.MicInfo().Contains("Retrying"),"G935 only retry");
   design.PaintScreen(g);
  }
 }
 static void Profiles(){
  var c=new Config();
  c.ChooseHead("v","VoiceMeeter Input",false);
  c.ChooseHead("a","Sluchátka (G522 LIGHTSPEED)",true);
  c.ChooseHead("b","Reproduktory (3 - Logitech G935/G933s Gaming Headset)",true);
  c.Speakers.Choose("s","Desktop speakers (USB)");
  var inputs=new Dictionary<string,string>{{"m2","Mikrofon (Logitech G935/G933s)"},{"m1","Microphone (G522)"},{"x","VoiceMeeter G522"}};
  var s=new SharedSettings();
  Check(s.Validate(c)!=null,"Empty profile");
  s.Populate(c,inputs);
  Check(s.Validate(c)==null&&s.Phones[0]=="a"&&s.Phones[1]=="b","Only physical headsets");
  Check(s.Mics[0]=="m1"&&s.Mics[1]=="m2"&&!s.Mic[0]&&!s.Mic[1],"Unique USB mics suggested, never armed");
  inputs.Add("chat","Chat mic (G522)");
  Check(SharedSettings.MicFor(c.Heads[1],inputs)=="","Ambiguous mic requires explicit choice");
  Check(SharedSettings.MicFor(new Headset(),inputs)=="","No guess for a headset without a USB sensor");
  s.Mic[0]=s.Mic[1]=true;
  var devices=new SharedDevices(s,"s");
  s.Mics[0]="";
  Check(s.Validate(c)!=null,"Armed without microphone");
  s.Mic[0]=false;
  Check(s.Validate(c)==null,"Listen only");
  s.Mics[0]="M2";
  Check(s.Validate(c)!=null,"Same mic assigned twice");
  s.Mics[0]="m1";s.Phones[0]="B";
  Check(s.Validate(c)!=null,"Same headset assigned twice");
  s.Phones[0]="v";
  Check(s.Validate(c)!=null,"Virtual headset");
  s.Phones[0]="a";c.Speakers.Name="Voicemeeter Input";
  Check(s.Validate(c)!=null,"Virtual speakers");
  c.Speakers.Name="Desktop speakers";
  c.ChooseHead("c","Bluetooth",true);
  s.Select(1,c.Head,inputs);
  Check(s.Phones[1]=="c"&&!s.Mic[1]&&s.Mics[1]=="","Changing headphones disarms the previous mic");
  Check(devices.Phones[1]=="b"&&devices.Mics[1]=="m2","Snapshot keeps independent device IDs");
  s.Mic[0]=s.Mic[1]=true;s.Disarm();
  Check(!s.Mic[0]&&!s.Mic[1],"Disarm both mics");
 }
 static void SaveAndLoad(){
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".txt");
  try{
   var s=SharedSettings.Load(path);
   Check(!s.Mic[0]&&!s.Mic[1],"No settings on first use");
   s.Phones=new[]{"a","b"};s.Mics=new[]{"m1","m2"};s.Mic[0]=s.Mic[1]=true;
   s.SendVoice=s.UseWindowsMic=s.Auto[0]=true;s.Talk=false;s.GuestPid=123;
   s.Voice=new Bridge("o","i","return","send",true);
   s.Gain[0]=122;s.Gain[1]=900;
   s.Save(path);s.Volume[0]=-1;s.Volume[1]=300;s.Save(path);
   var copy=SharedSettings.Load(path);
   Check(!copy.Mic[0]&&!copy.Mic[1]&&copy.Mics[0]=="m1"&&copy.Mics[1]=="m2","Mic choices persist, permission does not");
   Check(!copy.Talk&&!copy.SendVoice&&!copy.UseWindowsMic&&!copy.Auto[0],"No mic permission after restart");
   Check(copy.Voice==null&&copy.GuestPid==0&&copy.Gain[0]==122&&copy.Gain[1]==150,"No stale sessions, keep mic gains");
   Check(copy.Volume[0]==0&&copy.Volume[1]==100,"Clamp levels from disk");
   s.Mics[1]="M1";s.Save(path);
   Check(SharedSettings.Load(path).Phones[0]=="","Discard duplicate mic settings");
   File.WriteAllLines(path,new[]{"SoundFlip Shared 1","1","1","a"});
   copy=SharedSettings.Load(path);
   Check(copy.Phones[0]==""&&!copy.Mic[0]&&!copy.Mic[1],"Truncated settings reset safely");
  }finally{File.Delete(path);File.Delete(path+".new");}
 }
 static void Levels(){
  var s=new SharedSettings();
  s.Mics=new[]{"m1","m2"};s.Mic[0]=s.Mic[1]=true;
  s.Talk=s.SendVoice=true;s.Auto[0]=true;
  Check(!new SharedLevels(s,"On","On").Send,"No route, no combined recording path");
  s.Voice=new Bridge("o","i","return","send",true);
  var states=new[]{"On","Off","Checking","Unknown","Waiting","",null};
  foreach(var a in states)foreach(var b in states){
   var plan=new SharedLevels(s,a,b);
   Check(plan.Mic1==(a=="On")&&plan.Mic2==(b=="On")&&plan.Send,"Confirmed power required for "+a+" / "+b);
   Check(plan.Speakers==(a=="Off"&&b=="Off"),"Speaker fallback "+a+" / "+b);
  }
  var levels=new SharedLevels(s,"On","On");
  s.Gain[0]=0;
  Check(!new SharedLevels(s,"On","On").Mic1&&new SharedLevels(s,"On","On").Mic2,"Zero gain mutes one mic");
  s.Disarm();s.Volume[0]=0;
  Check(levels.Mic1&&levels.Mic2&&levels.Auto1&&!levels.Auto2&&levels.Vol1>0,"Immutable levels snapshot");
  var muted=new SharedLevels(s,"On","On");
  Check(!muted.Mic1&&!muted.Mic2&&!muted.Send&&muted.Vol1==0,"Disarm for next plan");
 }
 public static int Run(){
  checks=0;Devices();Layout();Profiles();SaveAndLoad();Levels();return checks;
 }
}
