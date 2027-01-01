// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;

static class MicConsentTests {
 static int passed;
 static void Check(bool good,string test){
  if(!good)throw new Exception("Local microphones: "+test);
  passed++;
 }
 static SharedSettings Pair(){
  return new SharedSettings{Phones=new[]{"main","guest"},Mics=new[]{"a","b"}};
 }
 static Config Devices(){
  var c=new Config();
  c.ChooseHead("main","Sluchátka (G522 LIGHTSPEED)",false);
  c.ChooseHead("guest","Reproduktory (3 - Logitech G935/G933s)",true);
  c.Speakers.Choose("room","Desktop speakers");c.Enabled=true;
  return c;
 }
 static Dictionary<string,string> Inputs(){
  return new Dictionary<string,string>{{"a","G522 microphone"},{"b","Mikrofon (Logitech G935/G933s)"}};
 }
 static void Activation(string path){
  var s=Pair();var c=Devices();var inputs=Inputs();
  var opt=MicConsent.Load(path);
  Check(!opt.Enabled&&!opt.Matches(s,c)&&!opt.Apply(s,"On","On",inputs),"default off");
  Check(opt.Validation(s,c,inputs)==null&&!opt.Enabled,"validation is not consent");
  Check(opt.Enable(s)&&opt.Matches(s,c),"bind pair and headset microphones");
  opt.Save(path);
  opt=MicConsent.Load(path);
  Check(opt.Enabled&&opt.Matches(s,c)&&opt.Matches(s),"resume after restart");
  foreach(string a in new[]{"On","Off","Checking","Unknown","Waiting","",null})
   foreach(string b in new[]{"On","Off","Checking","Unknown","Waiting","",null}){
    s.Auto[0]=s.Auto[1]=s.UseWindowsMic=s.SendVoice=true;s.Talk=false;
    s.Mic[0]=s.Mic[1]=true;s.Voice=new Bridge("bus","record","Input","Output",false);
    bool both=a=="On"&&b=="On";
    Check(opt.Apply(s,a,b,inputs)==both&&s.Mic[0]==both&&s.Mic[1]==both,"power "+a+" / "+b);
    Check(!s.Auto[0]&&!s.Auto[1]&&!s.UseWindowsMic&&!s.SendVoice&&s.Talk&&s.Voice==null,"local only");
   }
  Check(opt.CanContinue(s,c,inputs),"exact pair remains eligible for local continuation");
  s.UseWindowsMic=true;
  Check(!opt.CanContinue(s,c,inputs),"no hold on Windows mic route");
  s.UseWindowsMic=false;
  inputs.Remove("b");inputs["other"]="G935 microphone";
  Check(!opt.CanContinue(s,c,inputs),"no continuation after mic change");
  Check(opt.Apply(s,"On","On",inputs)&&s.Mic[0]&&!s.Mic[1]&&s.Mics[1]=="b","never substitute by model");
  inputs["b"]="Logitech G933s microphone";
  Check(opt.Apply(s,"On","On",inputs)&&s.Mic[0]&&s.Mic[1],"reconnect exact mic with model alias");
  inputs["b"]="Logitech G522";
  Check(opt.Apply(s,"On","On",inputs)&&s.Mic[0]&&!s.Mic[1],"changed model");
  inputs["b"]="Stereo Mix (G935)";
  Check(opt.Apply(s,"On","On",inputs)&&!s.Mic[1],"changed to loopback");
  inputs=Inputs();inputs.Remove("a");
  Check(opt.Apply(s,"On","On",inputs)&&!s.Mic[0]&&s.Mic[1],"guest works without main mic");
  Check(!opt.Apply(s,"On","On",null)&&!s.Mic[0]&&!s.Mic[1],"no inventory");
  inputs=Inputs();
  c.Heads[1].SetReceiver(null);
  Check(!opt.Matches(s,c),"saved receiver removed");
  c.Heads[1].SetReceiver(new Receiver("1234:abcd","Other"));
  Check(!opt.Matches(s,c),"saved receiver changed");
  c=Devices();
  Array.Reverse(s.Phones);
  Check(!opt.Matches(s,c)&&!opt.Apply(s,"On","On",inputs),"headsets swapped");
  Array.Reverse(s.Phones);Array.Reverse(s.Mics);
  Check(!opt.Matches(s,c)&&!opt.Apply(s,"On","On",inputs),"mics swapped");
  s=Pair();s.Mics[1]="replacement";
  Check(!opt.Matches(s)&&!opt.Apply(s,"On","On",inputs),"mics replaced");
  opt.Disable();opt.Save(path);
  Check(!MicConsent.Load(path).Enabled&&File.ReadAllLines(path).Length==2,"revocation persisted");
 }
 static void Choices(){
  var c=Devices();var s=Pair();var opt=new MicConsent();
  foreach(var label in new[]{"G522 microphone","Line In","Směšovač stereo","Stereo Mix","Voicemeeter","CABLE Output","",null}){
   var inputs=Inputs();inputs["b"]=label;
   Check(opt.Validation(s,c,inputs)!=null&&!opt.Enable(s),"reject "+label);
  }
  Check(opt.Validation(s,c,null)!=null&&!opt.Enable(s),"missing inventory");
  Check(opt.Validation(s,c,Inputs())==null,"ready");
  s.Mics[1]="other";
  Check(!opt.Enable(s),"reject changed selection after confirmation");
  foreach(string bad in new[]{""," ",null,"a","A","main","guest"," guest","bad\nname","b\0","bad\r",new string('x',1025)}){
   s.Mics[1]=bad;
   Check(!opt.Enable(s),"malformed input ID");
  }
  Check(!opt.Enable(null)&&!opt.Enable(new SharedSettings{Phones=null}),"missing preferences");
  s=Pair();
  c.Heads[1].SetReceiver(new Receiver("1234:9876","Another receiver"));
  Check(opt.Validation(s,c,Inputs())!=null&&!opt.Enable(s),"conflicting USB model");
  c.Heads[0].SetReceiver(null);c.Heads[1].SetReceiver(null);
  c.Heads[0].Name="Headset A";c.Heads[1].Name="Headset B";
  var unknown=new Dictionary<string,string>{{"a","Microphone A"},{"b","Microphone B"}};
  Check(opt.Validation(s,c,unknown)==null&&opt.Enable(s)&&opt.Matches(s,c),"explicit pair with generic names");
  Check(opt.Apply(s,"On","On",unknown)&&s.Mic[0]&&s.Mic[1],"support manual mapping");
  c.Heads[0].SetReceiver(new Receiver("ffff:aaaa","Changed"));
  Check(!opt.Matches(s,c),"unrelated USB receiver added");
 }
 static void Files(string path){
  var opt=new MicConsent();var s=Pair();
  Check(opt.Enable(s),"explicit pair");opt.Save(path);
  Check(MicConsent.Load(path).Matches(s),"ID-only round trip");
  var ok=File.ReadAllLines(path);
  for(int n=0;n<ok.Length;n++){
   File.WriteAllLines(path,new List<string>(ok).GetRange(0,n));
   Check(!MicConsent.Load(path).Enabled,"truncation "+n);
   var altered=(string[])ok.Clone();altered[n]=n>=3&&n<7?"":"invalid";
   File.WriteAllLines(path,altered);Check(!MicConsent.Load(path).Enabled,"bad field "+n);
  }
  File.WriteAllBytes(path,new byte[]{0xc0,0xff});Check(!MicConsent.Load(path).Enabled,"invalid encoding");
  File.WriteAllBytes(path,new byte[33000]);Check(!MicConsent.Load(path).Enabled,"oversized file");
 }
 public static int Run(){
  passed=0;
  string dir=Path.Combine(Path.GetTempPath(),"sf-mics-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   string file=Path.Combine(dir,"LocalMics.txt");
   Activation(file);Choices();Files(file);
   Check(Directory.GetFiles(dir,"*.new").Length==0,"atomic save");
  }finally{Directory.Delete(dir,true);}
  return passed;
 }
}
