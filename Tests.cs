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
 static void Main(){
  TestTray();
  const string here=@"C:\Sound Flip\SoundFlip.exe";
  Check(!StartupChoice.IsCurrent(null,here),"No startup setting");
  Check(!StartupChoice.IsCurrent(@"""C:\Old\SoundFlip.exe"" /tray",here),"Different installation");
  Check(StartupChoice.IsCurrent(@"""C:\Sound Flip\SoundFlip.exe"" /tray",here),"Current installation");
  Check(!StartupChoice.IsCurrent(@"""C:\Sound Flip\SoundFlip.exe"" /tray unexpected",here),"Different arguments");
  var pair=Config.Load(new[]{"h","s","1","G522","Razer"});
  Check(pair.Enabled&&pair.Sensor=="046d:0b18","migration");
  Check(pair.Head.Locked&&pair.Speakers.Locked,"old selections locked");
  Check(!pair.Speakers.Choose("new","Default"),"speaker lock");
  Check(!pair.Head.Choose("new","Default"),"headphone lock");
  var outputs=new Dictionary<string,string>{{"h","Headphones"},{"hdmi","Monitor"}};
  string log="";
  var router=new Router();
  Func<string,string> probe=raw=>router.Evaluate(pair,outputs,raw,s=>log+=s);
  Check(probe("false")=="checking"&&log=="","debounce");
  Check(probe("false")=="waitSpeakers"&&log=="","offline boot");
  Check(probe("false")=="waitSpeakers"&&log==""&&pair.Speakers.Name=="Razer","no default fallback");
  Check(probe("true")=="head"&&log=="h","headphones without Razer");
  Check(probe("true")=="head"&&log=="h","no repeat");
  Check(probe("false")=="checking"&&probe("error")=="unknown"&&probe("false")=="checking"&&log=="h","probe lost");
  Check(probe("false")=="waitSpeakers"&&log=="h","silent waiting");
  outputs.Add("s","Windows name changed");
  Check(probe("false")=="speakers"&&log=="hs"&&pair.Speakers.Name=="Razer","Razer on");
  outputs.Remove("s");probe("false");outputs.Add("s","Razer");probe("false");
  Check(log=="hss","reconnect");
  outputs.Remove("h");
  Check(probe("true")=="waitHead"&&log=="hss","headphones unavailable");
  outputs.Add("h","G522");probe("true");Check(log=="hssh","headphones reappear");
  pair.Enabled=false;probe("false");probe("false");Check(log=="hssh","paused");
  string path=Path.GetTempFileName();
  try{
   pair.Save(path);pair.Save(path);pair=Config.Load(File.ReadAllLines(path));
   Check(pair.Head.Locked&&pair.Speakers.Locked&&!pair.Enabled&&pair.Speakers.Name=="Razer","saved state");
   pair.Speakers.Locked=false;pair.Save(path);pair=Config.Load(File.ReadAllLines(path));
   Check(pair.Head.Locked&&!pair.Speakers.Locked,"separate locks");
   Check(pair.Speakers.Choose("s","Razer"),"unlocked edit");
   pair.Sensor=pair.SensorName="";pair.Enabled=true;pair.Save(path);
   pair=Config.Load(File.ReadAllLines(path));Check(pair.Sensor==""&&pair.Enabled&&pair.Pair,"Windows mode persisted");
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
