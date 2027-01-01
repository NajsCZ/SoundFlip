// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;

static class AutoShareTests {
 static int passed;
 static void Check(bool ok,string label){
  if(!ok)throw new Exception("Auto sharing: "+label);
  passed++;
 }
 static AutoShare Enabled(){
  var rule=new AutoShare();rule.Enable("host","guest");return rule;
 }
 static void Idle(AutoShare rule,string label){
  Check(!rule.Enabled&&rule.First==""&&rule.Second==""&&
   rule.Poll("On","On",false,false,0)==AutoAction.None,label);
 }

 // Simulated physical outputs and HeadsetControl readings exercise the real
 // Router with elapsed time and per-receiver confirmation. All times and device writes are local.
 sealed class Rack {
  internal Config config=new Config();
  internal Router router;
  internal SharedSettings pair=new SharedSettings();
  internal AutoShare rule=Enabled();
  internal Dictionary<string,string> devices=new Dictionary<string,string>{
   {"host","G522 LIGHTSPEED"},{"guest","G935/G933s"},{"room","Desktop speakers (USB)"}};
  internal string output="";
  internal bool running;
  internal long now;
  internal Rack(){
   router=new Router(()=>now);
   config.ChooseHead("host",devices["host"],false);
   config.ChooseHead("guest",devices["guest"],true);
   config.Speakers.Choose("room",devices["room"]);config.Enabled=true;
   pair.Populate(config,new Dictionary<string,string>());
   Check(rule.Matches(pair),"ordered physical pair");
  }
  internal void Scan(string first,string second,AutoAction expected,string host,string guest){
   now+=1400;
   var readings=new Dictionary<string,string>{{Detector.G522,first},{Detector.G935,second}};
   router.Evaluate(config,devices,readings,delegate(string id){output=id;});
   string a=router.State(config.Heads[0]),b=router.State(config.Heads[1]);
   Check(a==host&&b==guest,"router states "+a+" / "+b);
   AutoAction action=rule.Poll(a,b,running,false,now);
   Check(action==expected,"action "+a+" / "+b+" expected "+expected);
   if(action!=AutoAction.None)running=action==AutoAction.Start;
  }
 }
 static void Transitions(string dir){
  var rig=new Rack();
  string autoPath=Path.Combine(dir,"AutoShare.txt"),shared=Path.Combine(dir,"Shared.txt");
  rig.pair.Save(shared);rig.rule.Save(autoPath);
  for(int i=0;i<3;i++)rig.Scan("true","false",AutoAction.None,"On","Checking");
  rig.Scan("true","false",AutoAction.None,"On","Off");
  Check(!rig.running&&rig.output=="host","G522 alone");
  rig.Scan("true","true",AutoAction.Start,"On","On");
  rig.Scan("true","true",AutoAction.None,"On","On");
  rig.Scan("false","true",AutoAction.None,"Checking","On");
  Check(rig.running&&!new SharedLevels(rig.pair,"Checking","On").First,"one uncertain scan mutes host");
  rig.Scan("false","true",AutoAction.Stop,"Off","On");
  Check(!rig.running&&rig.output=="guest","G935 alone");
  for(int i=0;i<3;i++)rig.Scan("false","false",AutoAction.None,"Off","Checking");
  rig.Scan("false","false",AutoAction.None,"Off","Off");
  Check(rig.output=="room","back to Desktop speakers");
  rig=new Rack{rule=AutoShare.Load(autoPath),pair=SharedSettings.Load(shared)};
  Check(rig.rule.Matches(rig.pair)&&!rig.pair.Mic[0]&&!rig.pair.Mic[1],"restart retains only listening consent");
  rig.Scan("false","false",AutoAction.None,"Checking","Checking");
  for(int i=0;i<2;i++)rig.Scan("false","false",AutoAction.None,"Off","Checking");
  rig.Scan("false","false",AutoAction.None,"Off","Off");
  rig.Scan("true","true",AutoAction.Start,"On","On");
  rig=new Rack{rule=AutoShare.Load(autoPath),pair=SharedSettings.Load(shared)};
  rig.Scan("true","true",AutoAction.Start,"On","On");
  rig.Scan("true","false",AutoAction.None,"On","Checking");
  rig.Scan("true","true",AutoAction.None,"On","On");
  rig.Scan("true","",AutoAction.None,"On","Checking");
  rig.Scan("true","",AutoAction.Stop,"On","Unknown");
  rig.Scan("true","true",AutoAction.Start,"On","On");
  rig.devices.Remove("guest");
  rig.Scan("true","true",AutoAction.Stop,"On","Waiting");
  rig.Scan("true","Waiting for receiver",AutoAction.None,"On","Checking");
  rig.Scan("true","Waiting for receiver",AutoAction.None,"On","Off");
  rig.devices["guest"]="G935/G933s";
  rig.Scan("true","true",AutoAction.Start,"On","On");
 }
 static void Handoffs(){
  foreach(var a in new[]{"true","false",""})foreach(var b in new[]{"true","false",""}){
   foreach(bool speakers in new[]{true,false}){
    var r=new Rack();
    if(!speakers)r.devices.Remove("room");
    var readings=new Dictionary<string,string>{{Detector.G522,a},{Detector.G935,b}};
    var route=r.router;
    string output="";
    route.Evaluate(r.config,r.devices,readings,id=>{});
    route.Handoff(r.config,id=>output=id);
    if(a=="false"||b=="false")Check(output=="","no early handoff on a single off sample");
    output="";
    for(int k=0;k<3;k++){
     r.now+=1400;
     route.Evaluate(r.config,r.devices,readings,id=>{});
    }
    route.Handoff(r.config,id=>output=id);
    string expected=a=="true"&&b!="true"?"host":b=="true"&&a!="true"?"guest":
       a=="false"&&b=="false"&&speakers?"room":"";
    Check(output==expected,"handoff for "+a+" / "+b);
    if(output!="")route.Evaluate(r.config,r.devices,readings,id=>{throw new Exception("Repeated device write");});
    r.config.Enabled=false;
    route.Handoff(r.config,id=>{throw new Exception("Handoff while disabled");});
   }
  }
 }
 static void Resume(string dir){
  var r=new Rack();
  string prefs=Path.Combine(dir,"SoundFlip-Headsets.txt"),mix=Path.Combine(dir,"Native.txt"),opt=Path.Combine(dir,"AutoShare.txt");
  r.config.Speakers.Locked=true;r.config.Head.Locked=true;r.pair.Volume[1]=43;
  r.pair.Mic[0]=r.pair.Mic[1]=r.pair.SendVoice=r.pair.UseWindowsMic=true;
  r.config.Save(prefs);r.pair.Save(mix);r.rule.Save(opt);
  var cfg=Config.Load(File.ReadAllLines(prefs));
  var pair=SharedSettings.Load(mix);
  var rule=AutoShare.Load(opt);
  Check(cfg.Enabled&&cfg.Pair&&cfg.Head.Locked&&cfg.Speakers.Locked,"restore locked devices");
  Check(pair.Volume[1]==43&&pair.Validate(cfg)==null&&rule.Matches(pair),"valid saved guest and volume");
  Check(!pair.Mic[0]&&!pair.Mic[1]&&!pair.UseWindowsMic&&!pair.SendVoice,"no microphone opt-in on restart");
  var boot=new Router();
  var raw=new Dictionary<string,string>{{Detector.G522,"true"},{Detector.G935,"true"}};
  r.devices.Remove("room");
  boot.Evaluate(cfg,r.devices,raw,id=>{});
  Check(rule.Poll(boot.State(pair.GetHead(cfg,0)),boot.State(pair.GetHead(cfg,1)),false,false,0)==AutoAction.Start,
   "resume with both headsets, speakers unavailable");
 }
 static void States(){
  string[] states={"On","Off","Checking","Unknown","Waiting","","on",null};
  foreach(string a in states)foreach(string b in states){
   bool both=a=="On"&&b=="On";
   bool temporary=(a=="On"||a=="Checking")&&(b=="On"||b=="Checking");
   var rule=Enabled();
   Check(rule.Poll(a,b,false,false,0)==(both?AutoAction.Start:AutoAction.None),"strict start");
   Check(rule.Poll(a,b,false,false,1)==AutoAction.None,"no duplicate start");
   rule=Enabled();
   Check(rule.Poll(a,b,true,false,2)==(temporary?AutoAction.None:AutoAction.Stop),"active session");
   Check(rule.Poll(a,b,true,false,3)==(temporary&&!both?AutoAction.Stop:AutoAction.None),"bounded confirmation");
   Check(rule.Poll(a,b,true,true,4)==AutoAction.None,"stopping");
   Check(rule.Poll("On","On",false,true,5)==AutoAction.None,"wait for cleanup");
   Check(rule.Poll("On","On",false,false,6)==AutoAction.Start,"rearm after cleanup");
  }
  var p=Enabled();
  Check(p.Poll("On","On",false,false,0)==AutoAction.Start,"pending start");
  Check(p.Poll("Off","On",false,false,1)==AutoAction.Stop,"cancel pending start");
  Check(p.Poll("On","On",true,false,2)==AutoAction.None,"no restart during stop");
  p.Disable();
  Check(p.Poll("Off","Off",true,false,3)==AutoAction.None,"leave manual session alone");
 }
 static void Failures(){
  var rule=Enabled();long now=100;
  Check(rule.Poll("On","On",false,false,now)==AutoAction.Start,"first attempt");
  foreach(int delay in new[]{8000,16000,32000,60000,60000}){
   rule.Failed(now);
   Check(rule.Poll("On","Unknown",false,false,now+1)==AutoAction.None,"unknown during retry");
   Check(rule.Poll("Waiting","On",false,false,now+2)==AutoAction.None,"missing endpoint during retry");
   Check(rule.Poll("Checking","On",false,false,now+3)==AutoAction.None,"single missed reading");
   Check(rule.Poll("On","On",false,false,now+delay-1)==AutoAction.None,"cooldown "+delay);
   now+=delay;
   Check(rule.Poll("On","On",false,false,now)==AutoAction.Start,"retry "+delay);
   Check(rule.Poll("On","On",false,false,now+1)==AutoAction.None,"retry pending");
   Check(rule.Poll("On","On",true,false,now+2)==AutoAction.None,"starting");
   now+=5;
  }
  rule.Failed(now);
  Check(rule.Poll("On","Off",false,false,now+1)==AutoAction.None,"power cycle");
  Check(rule.Poll("On","On",false,false,now+2)==AutoAction.Start,"immediate fresh attempt");
  rule.Failed(now+3);
  Check(rule.Poll("On","On",false,false,now+8003)==AutoAction.Start,"delay resets on power cycle");
  rule.Failed(now+8004);rule.Reset();
  Check(rule.Enabled&&rule.First=="host"&&rule.Second=="guest"&&
        rule.Poll("On","On",false,false,now+8005)==AutoAction.Start,"reset leaves pair intact");
  rule.Failed(now+8006);rule.Enable("guest","host");
  Check(rule.Poll("On","On",false,false,now+8007)==AutoAction.Start,"new pair starts independently");
  rule.Failed(long.MaxValue-5);
  Check(rule.Poll("On","On",false,false,long.MaxValue)==AutoAction.None,"deadline does not wrap");
 }
 static void Settings(string dir){
  var path=Path.Combine(dir,"Preferences.txt");
  Idle(AutoShare.Load(path),"first launch");
  var rule=Enabled();rule.Save(path);
  var saved=File.ReadAllLines(path);
  Check(saved.Length==4&&saved[1]=="1"&&saved[2]=="host"&&saved[3]=="guest","persist only pair and opt-in");
  var copy=AutoShare.Load(path);
  Check(copy.Matches(new SharedSettings{Phones=new[]{"HOST","Guest"}}),"case insensitive device IDs");
  Check(!copy.Matches(null)&&!copy.Matches(new SharedSettings{Phones=null}),"missing profile");
  foreach(var pair in new[]{new[]{"guest","host"},new[]{"host","new"},new[]{"host","HOST"},new[]{"host"},new[]{"",""}})
   Check(!copy.Matches(new SharedSettings{Phones=pair}),"reject stale or reversed pair");
  rule.Disable();rule.Save(path);Idle(AutoShare.Load(path),"persist opt-out");
  Check(Directory.GetFiles(dir,"*.new").Length==0,"no temporary files left");
  foreach(string bad in new[]{null,"","  ","guest","GuEsT","host\nid","host\rid","host\0id"," id"}){
   rule.Enable(bad,"guest");Idle(rule,"invalid first ID");
   rule.Enable("guest",bad);Idle(rule,"invalid second ID");
  }
  string h=saved[0];
  foreach(string[] lines in new[]{new string[0],new[]{h,"1","host"},new[]{"Unknown","1","host","guest"},
    new[]{h,"1","host","guest","extra"},new[]{h,"true","host","guest"},new[]{h,"0","host","guest"},
    new[]{h,"1","host","HOST"},new[]{h,"1","host"," "},new[]{h,"1","host","bad\0id"},
    new[]{h,"1","host",new string('x',9000)}}){
   File.WriteAllLines(path,lines);Idle(AutoShare.Load(path),"malformed file");
  }
  File.WriteAllBytes(path,new byte[]{0xC0,0xFF});Idle(AutoShare.Load(path),"invalid encoding");
 }
 public static int Run(){
  passed=0;
  string dir=Path.Combine(Path.GetTempPath(),"sf-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{Settings(dir);Transitions(dir);States();Failures();Handoffs();Resume(dir);}
  finally{Directory.Delete(dir,true);}
  return passed;
 }
}
