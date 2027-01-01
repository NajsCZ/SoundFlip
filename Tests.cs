// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
class Tests {
 static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;}
 static void TestTray(){
  int hidden=0,closed=0;
  TrayLifetime tray=null;
  tray=new TrayLifetime(()=>hidden++,delegate{
   // WinForms can report the same reason for Close() and the title-bar X.
   var exit=new FormClosingEventArgs(CloseReason.UserClosing,false);
   tray.OnClosing(exit,true);
   if(!exit.Cancel)closed++;
  });
  var early=new FormClosingEventArgs(CloseReason.UserClosing,false);
  tray.OnClosing(early,false);
  Check(!early.Cancel&&hidden==0,"No hidden window when the tray is unavailable");
  for(int i=1;i<=3;i++){
   var x=new FormClosingEventArgs(CloseReason.UserClosing,false);
   tray.OnClosing(x,true);
   Check(x.Cancel&&hidden==i&&closed==0,"Hide to tray after reopening "+i);
  }
  foreach(var reason in new[]{CloseReason.WindowsShutDown,CloseReason.TaskManagerClosing,
                             CloseReason.ApplicationExitCall,CloseReason.FormOwnerClosing}){
   var systemClose=new FormClosingEventArgs(reason,false);
   tray.OnClosing(systemClose,true);
   Check(!systemClose.Cancel&&hidden==3,"Allow "+reason);
  }
  tray.Exit();
  Check(closed==1&&hidden==3,"Exit from the tray closes the app");
  tray.Exit();
  Check(closed==1,"Ignore repeated exit requests");
 }
 // Both USB playback endpoints stay visible even when the headsets are off.
 // The map of receiver readings is intentionally independent of Windows audio.
 sealed class Rig {
  public Config C=new Config();
  long now;
  public Router R;
  public Dictionary<string,string> Outputs=new Dictionary<string,string>{
   {"h1","Headphones (Logitech G522 LIGHTSPEED)"},{"h2","Speakers (Logitech G935)"},{"s","Desktop speakers"}
  };
  public List<string> Applied=new List<string>();
  public Rig(){
   R=new Router(()=>now);
   C.Speakers.Choose("s",Outputs["s"]);
   C.ChooseHead("h1",Outputs["h1"],false);
   C.ChooseHead("h2",Outputs["h2"],true);
   C.Enabled=true;
  }
  public string Settle(string first,string second){
   string result="";
   for(int i=0;i<5;i++)result=Poll(first,second);
   return result;
  }
  public string Poll(string first,string second){
   now+=1100;
   var readings=new Dictionary<string,string>();
   if(first!=null)readings[Detector.G522]=first;
   if(second!=null)readings[Detector.G935]=second;
   return R.Evaluate(C,Outputs,readings,Applied.Add);
  }
  public string Last {get{return Applied.Count==0?"":Applied[Applied.Count-1];}}
 }
 static void TestFreshProfile(){
  var ui=new Design();
  var t=new Rig{C=ui.cfg};
  var sharing=new SharedSettings();
  sharing.Populate(ui.cfg,new Dictionary<string,string>{{"mic","G522 microphone"}});
  Check(t.Settle("true","true")=="setup"&&t.Applied.Count==0,"Known receivers must not select a playback device");
  Check(ui.cfg.Head.Id==""&&ui.cfg.Head.Sensor==""&&ui.cfg.Speakers.Id=="","No preselected headset, receiver or speakers");
  Check(!ui.cfg.Enabled&&!ui.together&&!ui.autoMics&&!ui.startup,"All automation starts off");
  for(int i=0;i<2;i++)
   Check(sharing.Phones[i]==""&&sharing.Mics[i]==""&&!sharing.Mic[i],"Fresh sharing slot is empty and muted "+i);
 }
 static void TestUpgradeAndG935(){
  var t=new Rig();
  t.C=Config.Load(new[]{"h1","s","1","Sluchátka (G522 LIGHTSPEED - Wireless)","Desktop speakers (USB)",
   "1","1",Detector.G522,"Logitech G522 LIGHTSPEED"});
  var first=t.C.Head;
  Check(t.C.Enabled&&first.Locked&&t.C.Speakers.Locked,"Import a locked 2.1.3 pair");
  Check(t.C.ChooseHead("h2","Sluchátka (Logitech G935 Gaming Headset)",true)&&t.C.Enabled,
   "Adding G935 keeps automatic switching enabled");
  Check(first==t.C.Heads[0]&&first.Locked&&first.Sensor==Detector.G522&&t.C.Speakers.Id=="s"&&t.C.Speakers.Locked,
   "Keep existing G522 and Desktop speakers assignments when adding G935");
  t.C.Head.Locked=true;t.C.Enabled=true;
  t.C=Config.Load(t.C.Lines());
  Check(t.C.Head.Sensor==Detector.G935&&t.C.Head.Locked&&t.C.Heads.Count==2,"Reload locked G935");
  t.Poll("false","true");t.Poll("false","true");
  Check(t.Last=="h2","G935 plays with G522 off");
  t.Settle("false","false");
  Check(t.Last=="s","G935 off returns to Desktop speakers with both receivers plugged in");
  t.Outputs.Remove("h1");
  t.Poll("Waiting for receiver","true");t.Poll("Waiting for receiver","true");
  Check(t.Last=="h2","G935 plays without G522 receiver");
  t.Settle("Waiting for receiver","false");
  Check(t.Last=="s","G935 off returns to Desktop speakers without G522 receiver");
  t.Outputs["h1"]="G522";
  t.Poll("true","false");t.Poll("true","true");
  t.R.Invalidate();t.Poll("true","true");
  Check(t.Last=="h2","Audio output retry remembers headset priority");
 }
 static void TestG935Driver(){
  const string driver="Reproduktory (3 - Logitech G935/G933s Gaming Headset)";
  var lines=new[]{"SoundFlip Headsets 1","s","Desktop speakers (USB)","1","1","0",
   "h1","Sluchátka (G522 LIGHTSPEED - Wireless)","1",Detector.G522,"Logitech G522 LIGHTSPEED",
   "h2",driver,"1","",""};
  var t=new Rig();t.C=Config.Load(lines);t.Outputs["h2"]=driver;
  var c=t.C;
  Check(c.Enabled&&c.Selected==0&&c.Head.Sensor==Detector.G522&&c.Heads[1].Sensor==Detector.G935,"Repair 2.2.0 before first poll, including a non-selected entry");
  Check(c.Head.Locked&&c.Heads[1].Locked&&c.Speakers.Locked&&c.Speakers.Id=="s","Preserve all locks and shared speaker");
  Check(c.Heads[1].Name==driver&&c.Heads[1].FriendlyName=="Logitech G935","Keep the full Windows name behind a clear label");
  t.Settle("false","false");
  Check(t.Last=="s"&&t.R.Connected==0,"Two powered-off USB devices still listed as Windows speakers");
  t.Poll("true","false");t.Settle("false","false");
  t.Poll("false","true");t.Settle("false","false");
  Check(string.Join(",",t.Applied)=="s,h1,s,h2,s","Either headset turns off to Desktop speakers with both Windows endpoints present");
  c.Selected=1;
  var saved=c.Lines();
  Check(string.Join("\n",Config.Load(saved).Lines())==string.Join("\n",saved),"Repaired configuration is stable");
  c.Head.SetReceiver(null);
  Check(Config.Load(c.Lines()).Head.Sensor=="","Respect an explicit later Windows choice");
  c.Head.SetReceiver(new Receiver("1234:abcd","Custom"));
  Check(Config.Load(c.Lines()).Head.Sensor=="1234:abcd","Never overwrite a manual USB selection");
  lines[14]=Detector.G935;lines[15]="Logitech G935";
  Check(string.Join("\n",Config.Load(lines).Lines())==string.Join("\n",lines),"A 2.2.0 manual fix is preserved byte for byte in settings lines");
  lines[9]=lines[10]="";lines[7]=driver;
  Check(Config.Load(lines).Heads[0].Sensor=="","Do not steal an assigned USB ID from a later entry");
  c=new Config();c.Speakers.Choose("s","Desktop speakers");
  Check(c.ChooseHead("h1","Logitech G522",false)&&!c.Enabled,"Do not start switching on initial setup");
  c.Head.Locked=true;
  Check(c.ChooseHead("h2",driver,true)&&c.Head.Sensor==Detector.G935&&!c.Enabled,"Recognize driver on add without enabling paused automation");
  var found=new[]{new Receiver(Detector.G935,"Logitech G935"),new Receiver("1234:5678","Other"),new Receiver(Detector.G522,"Logitech G522")};
  var spare=c.AvailableReceivers(found,true);
  Check(spare.Count==1&&spare[0].Id=="1234:5678","Only offer unused USB receivers on add");
  Check(c.AvailableReceivers(found,false).Count==2,"Editing can keep the selected receiver");
  c.Enabled=true;
  Check(c.ChooseHead("h3","Renamed headset",true,spare[0])&&c.Head.Sensor=="1234:5678"&&c.Enabled,"One-step manual match for a renamed headset");
  Check(c.AvailableReceivers(found,true).Count==0,"No additional prompt if all receivers are used");
  Check(!c.ChooseHead("h4","Other",true,found[0])&&c.Enabled&&c.Heads.Count==3,"Never assign the same receiver twice");
  Check(c.ChooseHead("h3b","Replacement",false)&&!c.Enabled,"Replacing an existing output pauses switching");
 }
 static void TestPriority(){
  var t=new Rig();
  Check(t.Poll("false","false")=="checking"&&t.Applied.Count==0,"Confirm both power states on startup");
  Check(t.Settle("false","false")=="speakers"&&t.Last=="s"&&t.R.Connected==0,"Both USB dongles visible but off");
  Check(t.Poll("true","false")=="head"&&t.Last=="h1"&&t.R.Connected==1,"G522 alone");
  Check(t.Poll("true","true")=="head"&&t.Last=="h2"&&t.R.Connected==2,"G935 powered on later wins");
  t.C.Selected=0;
  t.Poll("true","true");
  Check(t.R.Active==t.C.Heads[1]&&t.Applied.Count==3,"Editing does not change priority or reapply output");
  t.Poll("true","false");
  Check(t.R.Confirming&&t.Last=="h2","Keep the latest headset on a single missed reading");
  t.Poll("true","true");
  Check(!t.R.Confirming&&t.Last=="h2"&&t.Applied.Count==3,"Transient miss does not switch outputs");
  t.Settle("true","false");
  Check(t.Last=="h1"&&t.R.Active==t.C.Heads[0]&&t.R.State(t.C.Heads[1])=="Off","Return to G522");
  t.Settle("false","false");
  Check(String.Join(",",t.Applied)=="s,h1,h2,h1,s","Only use speakers once neither headset is on");
  t.Poll("false","true");t.Poll("true","true");
  Check(t.Last=="h1"&&t.R.Connected==2,"Reverse power-up order gives G522 priority");
  t.Poll("false","true");t.Poll("false","true");
  Check(t.Last=="h2","Return to G935");
  t=new Rig();
  t.Poll("true","true");
  Check(t.C.Selected==1&&t.Last=="h1"&&t.R.Connected==2,"Startup tie uses first saved headset");
  t.Settle("true","false");
  Check(t.R.Connected==1&&t.Applied.Count==1&&t.Last=="h1","Inactive headset turning off must not reapply the same output");
  t=new Rig();
  t.Poll("true","true");
  t.C.Enabled=false;
  Check(t.Poll("false","true")=="testOn"&&t.Poll("false","true")=="testOn","Paused mode observes other headset");
  Check(t.Poll("false","false")!="speakers"&&t.Settle("false","false")=="testOff"&&t.Applied.Count==1,"Paused mode never applies outputs");
  t.C.Enabled=true;
  Check(t.Poll("false","false")=="speakers"&&t.Last=="s","Resume applies current state");
  t=new Rig();
  Check(t.C.ChooseHead("bt","Bluetooth headphones",true)&&t.C.Head.Sensor==""&&t.C.Enabled,"Third headset uses Windows availability");
  t.C.Enabled=true;
  t.Poll("true","false");t.Poll("true","true");
  t.Outputs["bt"]="Bluetooth headphones";
  t.Poll("true","true");
  Check(t.Last=="bt"&&t.R.Connected==3,"Bluetooth joined most recently");
  t.Outputs.Remove("bt");
  t.Poll("true","true");t.Poll("true","true");
  Check(t.Last=="h2"&&t.R.Connected==2&&!t.Applied.Contains("s"),"Bluetooth disconnect returns to latest USB headset");
  t.Outputs["bt"]="Bluetooth headphones";t.Poll("true","true");
  Check(t.Last=="bt","Returning Bluetooth headset becomes newest again");
 }
 static void TestUnavailable(){
  var t=new Rig();
  t.Settle("true","false");
  foreach(var error in new[]{"Waiting for receiver","Receiver check timed out.",null}){
   t.Poll("false","false");
   Check(t.Poll(error,"false")=="unknown"&&t.R.State(t.C.Heads[0])=="Unknown","Missing reading interrupts confirmation");
   t.Poll("false","false");
   Check(t.R.Confirming&&t.Applied.Count==1,"No speaker switch on transient error");
   t.Poll("true","false");
  }
  t.Outputs.Remove("h1");
  Check(t.Poll("true","false")=="waitHead"&&t.Last=="h1","Power detected but endpoint still starting");
  t.Outputs["h1"]="Logitech G522";
  Check(t.Poll("true","false")=="head"&&t.Applied.Count==2,"Endpoint restored and reapplied");
  t.Outputs.Remove("h1");
  t.Poll("Waiting for receiver","false");
  Check(t.R.Confirming&&t.Last=="h1","Unplugging receiver with endpoint still requires confirmation");
  Check(t.Poll("Waiting for receiver","false")=="speakers"&&t.Last=="s","Unplugged receiver and endpoint double-confirmed");
  t=new Rig();
  t.Poll("true","false");t.Poll("true","true");
  t.Outputs.Remove("h2");
  Check(t.Poll("true","true")=="head"&&t.Last=="h1","Use available headset while newest endpoint is missing");
  t.Outputs["h2"]="G935";t.Poll("true","true");
  Check(t.Last=="h2","Restore still-powered newest headset");
  t=new Rig();
  t.Poll("false",null);t.Poll("false",null);
  Check(t.Applied.Count==0,"Unknown USB status at boot does not activate speakers");
  Check(t.Poll("true",null)=="head"&&t.Last=="h1","Other valid receiver works while one is unknown");
 }
 static void RejectSettings(string[] lines,string reason){
  bool invalid=false;
  try{Config.Load(lines);}catch(InvalidDataException){invalid=true;}
  Check(invalid,reason);
 }
 static void TestProfiles(){
  var c=new Rig().C;
  Check(c.Heads.Count==2&&c.Selected==1&&c.Heads[0].Sensor==Detector.G522&&c.Head.Sensor==Detector.G935,"Each headset has its own sensor");
  Check(!c.ChooseHead("H1","Other",true)&&!c.ChooseHead("S","Other",true),"Reject duplicate endpoint and speaker endpoint");
  Check(!c.ChooseHead("h3","Logitech G935",true)&&!c.ChooseHead("h4","G522",false),"Reject duplicate receiver on add or replace");
  Check(c.Enabled&&c.Heads.Count==2&&c.Head.Id=="h2"&&c.SensorTaken("046D:0B18",c.Head),"Failed changes preserve selection and automation");
  c.Head.Locked=true;c.Speakers.Locked=true;
  Check(!c.RemoveSelected()&&!c.ChooseHead("h3","Other",false),"Locked headset cannot be removed or replaced");
  Check(c.ChooseHead("bt","My Bluetooth headset",true)&&c.Heads.Count==3&&c.Enabled,"Append without replacing a locked headset");
  c.Selected=1;c.Enabled=true;
  string path=Path.GetTempFileName();
  try{
   c.Save(path);var copy=Config.Load(File.ReadAllLines(path));
   Check(copy.Enabled&&copy.Selected==1&&copy.Heads.Count==3&&copy.Head.Id=="h2","Save and restore all profiles");
   Check(copy.Head.Locked&&copy.Speakers.Locked&&!copy.Heads[0].Locked&&!copy.Heads[2].Locked,"Independent saved locks");
   Check(copy.Head.Sensor==Detector.G935&&copy.Head.SensorName=="Logitech G935"&&copy.Heads[0].Sensor==Detector.G522&&copy.Heads[2].Sensor=="","Persist USB and Bluetooth modes");
   Check(String.Join("\n",copy.Lines())==String.Join("\n",c.Lines()),"Identical settings after reload");
   copy.Head.Locked=false;
   Check(copy.RemoveSelected()&&copy.Head.Id=="bt"&&copy.Selected==1&&!copy.Enabled,"Remove middle profile");
   Check(copy.RemoveSelected()&&copy.Selected==0&&copy.Head.Id=="h1","Remove last of two profiles");
   Check(copy.RemoveSelected()&&copy.Heads.Count==1&&copy.Head.Id==""&&!copy.Pair,"Empty configuration remains editable");
  }finally{File.Delete(path);}
  var bad=c.Lines();bad[11]="H1";RejectSettings(bad,"Reject duplicate saved endpoint");
  bad=c.Lines();bad[14]="046D:0B18";RejectSettings(bad,"Reject duplicate saved sensor");
  bad=c.Lines();Array.Resize(ref bad,bad.Length-1);RejectSettings(bad,"Reject truncated profile");
  foreach(var previous in new[]{"",Detector.G522,Detector.G935}){
   var migrated=Config.Load(new[]{"h2","s","1","Headphones (Logitech G935)","Desktop speakers","1","1",previous,"Old label"});
   Check(migrated.Enabled&&migrated.Head.Locked&&migrated.Speakers.Locked&&migrated.Head.Sensor==Detector.G935&&
    migrated.Head.SensorName=="Logitech G935","Migrate G935 with old receiver '"+previous+"'");
  }
  Check(Config.Load(new[]{"h2","s","1","G935","Desktop speakers"}).Head.Sensor==Detector.G935,"Migrate five-line G935");
  Check(Config.Load(new[]{"h","s","1"}).Head.Sensor==Detector.G522,"Legacy three-line G522");
  Check(Config.Load(new[]{"h2","s","1","G935","Desktop speakers","0","0","1234:5678","Other"}).Head.Sensor=="1234:5678","Preserve explicit unrelated receiver");
 }
 static void Main(){
  Console.WriteLine("{0} shared audio routing cases passed.",NativeMixTests.Run());
  Console.WriteLine("{0} shared device and preference checks passed.",SharedSettingsTests.Run());
  Console.WriteLine("{0} voice gate and test tone checks passed.",NativeToolsTests.Run());
  Console.WriteLine("{0} simulated stream and mute checks passed.",NativePumpTests.Run());
  Console.WriteLine("{0} speech and application volume checks passed.",SpeechDuckingTests.Run());
  Console.WriteLine("{0} guest capture and fallback checks passed.",GuestCaptureTests.Run());
  Console.WriteLine("{0} loopback format checks passed.",MirrorFormatTests.Run());
  Console.WriteLine("{0} automatic sharing and persistence checks passed.",AutoShareTests.Run());
  Console.WriteLine("{0} mixer and restore checks passed.",NativeDefaultsTests.Run());
  Console.WriteLine("{0} local microphone permission checks passed.",MicConsentTests.Run());
  Console.WriteLine("{0} simulated mirror return checks passed.",ReturnFilterTests.Run());
  TestTray();
  Console.WriteLine("{0} stability and diagnostics checks passed.",StabilityTests.Run());
  TestFreshProfile();
  TestUpgradeAndG935();
  TestG935Driver();
  TestPriority();
  TestUnavailable();
  TestProfiles();
  const string here=@"C:\Sound Flip\SoundFlip.exe";
  Check(!StartupChoice.IsCurrent(null,here),"No startup setting");
  Check(!StartupChoice.IsCurrent(@"""C:\Old\SoundFlip.exe"" /tray",here),"Different installation");
  Check(StartupChoice.IsCurrent(@"""C:\Sound Flip\SoundFlip.exe"" /tray",here),"Current installation");
  Check(!StartupChoice.IsCurrent(@"""C:\Sound Flip\SoundFlip.exe"" /tray unexpected",here),"Different arguments");
  var pair=Config.Load(new[]{"h","s","1","G522","Desktop speakers"});
  Check(pair.Enabled&&pair.Head.Sensor=="046d:0b18","migration");
  Check(pair.Head.Locked&&pair.Speakers.Locked,"old selections locked");
  Check(!pair.Speakers.Choose("new","Default"),"speaker lock");
  Check(!pair.Head.Choose("new","Default"),"headphone lock");
  var outputs=new Dictionary<string,string>{{"h","Headphones"},{"hdmi","Monitor"}};
  string log="";
  var router=new Router();
  Func<string,string> probe=raw=>router.Evaluate(pair,outputs,new Dictionary<string,string>{{pair.Head.Sensor,raw}},s=>log+=s);
  Check(probe("false")=="checking"&&log=="","debounce");
  Check(probe("false")=="waitSpeakers"&&log=="","offline boot");
  Check(probe("false")=="waitSpeakers"&&log==""&&pair.Speakers.Name=="Desktop speakers","no default fallback");
  Check(probe("true")=="head"&&log=="h","headphones without Desktop speakers");
  Check(probe("true")=="head"&&log=="h","no repeat");
  probe("false");Check(router.Confirming&&probe("error")=="unknown","probe lost");
  probe("false");Check(router.Confirming&&log=="h","probe error resets confirmation");
  Check(probe("false")=="waitSpeakers"&&log=="h","silent waiting");
  outputs.Add("s","Windows name changed");
  Check(probe("false")=="speakers"&&log=="hs"&&pair.Speakers.Name=="Desktop speakers","Desktop speakers on");
  outputs.Remove("s");probe("false");outputs.Add("s","Desktop speakers");probe("false");
  Check(log=="hss","reconnect");
  outputs.Remove("h");
  Check(probe("true")=="waitHead"&&log=="hss","headphones unavailable");
  outputs.Add("h","G522");probe("true");Check(log=="hssh","headphones reappear");
  pair.Enabled=false;probe("false");probe("false");Check(log=="hssh","paused");
  string path=Path.GetTempFileName();
  try{
   pair.Save(path);pair.Save(path);pair=Config.Load(File.ReadAllLines(path));
   Check(pair.Head.Locked&&pair.Speakers.Locked&&!pair.Enabled&&pair.Speakers.Name=="Desktop speakers","saved state");
   pair.Speakers.Locked=false;pair.Save(path);pair=Config.Load(File.ReadAllLines(path));
   Check(pair.Head.Locked&&!pair.Speakers.Locked,"separate locks");
   Check(pair.Speakers.Choose("s","Desktop speakers"),"unlocked edit");
   pair.Head.Sensor=pair.Head.SensorName="";pair.Enabled=true;pair.Save(path);
   pair=Config.Load(File.ReadAllLines(path));Check(pair.Head.Sensor==""&&pair.Enabled&&pair.Pair,"Windows mode persisted");
  }finally{File.Delete(path);}
  router.Reset();log="";probe("unknown");Check(log=="h","Windows mode active");
  outputs.Remove("h");probe("unknown");probe("unknown");Check(log=="hs","Bluetooth disconnected");
  outputs.Add("h","Bluetooth");probe("unknown");Check(log=="hsh","Bluetooth back");
  Check(!Config.Load(new[]{"h","h","1"}).Enabled,"no same endpoint");
  Check(String.Join(",",Support.Currencies)=="USD,EUR,CZK","currency order");
  Check(Support.Currencies[Support.DefaultCurrencyIndex]=="USD","default currency");
  foreach(string c in Support.Currencies){
   Check(Support.Donate(c,"25")=="https://paypal.me/najscz/25"+c,"payment URL "+c);
   Check(Support.Donate(c,"3,50")=="https://paypal.me/najscz/3.5"+c,"comma "+c);
   Check(Support.Donate(c,"3.05")=="https://paypal.me/najscz/3.05"+c,"point "+c);
  }
  foreach(string n in new[]{"","-1","0","0,00","1.333","1 000","1&foo=2","1,5.6","1e3"}){
   bool failed=false;try{Support.Donate("CZK",n);}catch(ArgumentException){failed=true;}
   Check(failed,"reject malformed amount");
  }
  bool invalid=false;try{Support.Donate("EUR/","1");}catch(ArgumentException){invalid=true;}
  Check(invalid,"currency validation");
  Check(Support.Contact(true).StartsWith("mailto:kingstoncz@gmail.com?")&&Support.Contact(true)!=Support.Contact(false),"contact");
  string copied="";
  Check(Support.CopyProjectLink(text=>copied=text)&&copied=="https://github.com/NajsCZ/SoundFlip","Copy only the public project link");
  Check(!Support.CopyProjectLink(text=>{throw new System.Runtime.InteropServices.ExternalException();}),"Clipboard busy offers a selectable link");
  Check(Design.Footer("shareApp")&&new Design().Caption("shareApp")=="Share app","Share app is separate from Shared mode");
  Check(Design.Footer("star")&&new Design().Caption("star")=="Star on GitHub","Optional GitHub star");
  foreach(var action in new[]{"shareApp","star"})foreach(var entry in Design.Areas)if(entry.Key!=action)
   Check(!Design.Areas[action].IntersectsWith(entry.Value),action+" stays clear of "+entry.Key);
  var app=Assembly.LoadFrom("SoundFlip.exe");
  foreach(int size in new[]{16,20,24,32,40,48,64,96,128}){
   using(var stream=app.GetManifestResourceStream("SoundFlip.ico"))using(var icon=new Icon(stream,size,size))
    Check(icon.Width==size&&icon.Height==size,"icon "+size);
  }
  using(var reader=new BinaryReader(app.GetManifestResourceStream("SoundFlip.ico"))){
   reader.BaseStream.Position=6+16*9;int width=reader.ReadByte(),height=reader.ReadByte();
   reader.BaseStream.Position+=10;int offset=reader.ReadInt32();reader.BaseStream.Position=offset+4;
   Check(width==0&&height==0&&reader.ReadInt32()==256&&reader.ReadInt32()==512,"ICO 256x256 DIB plus mask");
  }
  Console.WriteLine(n+" tray, routing, settings, link and icon checks passed.");
 }
}
