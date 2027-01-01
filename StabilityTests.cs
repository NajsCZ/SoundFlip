// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
static class StabilityTests {
 static int passed;
 static void Check(bool ok,string label){if(!ok)throw new Exception("Stability: "+label);passed++;}
 static void Roles(){
  int count=0;
  string[] roles={"other","G935","calls"};
  Action<string,int> write=(id,i)=>{roles[i]=id;count++;};
  Audio.ApplyChangedRoles("G935",i=>roles[i],write);
  Check(count==1&&roles[0]=="G935"&&roles[2]=="calls","only change wrong roles");
  Audio.ApplyChangedRoles("g935",i=>roles[i],write);
  Check(count==1,"avoid duplicate role writes");
  Audio.ApplyChangedRoles("G522",i=>roles[i],(id,i)=>{write(id,i);roles[1]=id;});
  Check(count==2&&roles[0]=="G522"&&roles[1]=="G522","linked roles");
  Audio.ApplyChangedRoles("G522",i=>{if(i==1)throw new COMException();return roles[i];},write);
  Check(count==3&&roles[2]=="calls","default missing");
  int errors=0;
  Action<Exception> failed=e=>errors++;
  Audio.ApplyChangedRoles("G522",i=>roles[i],write,true,failed);
  Check(count==4&&roles[2]=="G522","music already correct, only communications changes");
  Audio.ApplyChangedRoles("g522",i=>roles[i],write,true,failed);
  Check(count==4&&errors==0,"no reselection of live communications output");
  Audio.ApplyChangedRoles("monitor",i=>roles[i],(id,i)=>{write(id,i);roles[1]=roles[2]=id;},true,failed);
  Check(count==5&&roles[2]=="monitor","read linked call role after media switch");
  Audio.ApplyChangedRoles("headset",i=>roles[i],(id,i)=>{if(i==2)throw new COMException();write(id,i);},true,failed);
  Check(count==7&&errors==1&&roles[0]==roles[1]&&roles[2]=="monitor","failed communications write isolated");
  Audio.ApplyChangedRoles("headset",i=>{if(i==2)throw new COMException();return roles[i];},write,true,failed);
  Check(count==7&&errors==2,"failed communications read isolated");
  bool mediaFailure=false;
  try{Audio.ApplyChangedRoles("monitor",i=>roles[i],(id,i)=>{throw new COMException();},true,failed);}
  catch(COMException){mediaFailure=true;}
  Check(mediaFailure&&errors==2,"ordinary media errors still reach the router");
 }
 static void Calls(){
  string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N")+".txt");
  try{
   Check(!CallPreference.Load(path),"legacy users keep their defaults");
   System.IO.File.WriteAllText(path,"on");
   Check(!CallPreference.Load(path),"ignore invalid preference");
   CallPreference.Save(path,true);
   Check(CallPreference.Load(path),"opt-in persists");
   CallPreference.Save(path,false);
   Check(!CallPreference.Load(path),"opt-out persists");
  }finally{System.IO.File.Delete(path);}
  var c=new Config();c.ChooseHead("headset","Logitech G522",false);
  c.Speakers.Choose("monitor","Monitor");c.Enabled=true;
  var outputs=new Dictionary<string,string>{{"headset","Logitech G522"},{"monitor","Monitor"}};
  var raw=new Dictionary<string,string>();
  var r=new Router();
  string[] roles={"monitor","monitor","headset"};
  int writes=0;bool follow=false;
  Action<string> scan=v=>{
   raw[Detector.G522]=v;
   r.Evaluate(c,outputs,raw,id=>Audio.ApplyChangedRoles(id,i=>roles[i],(to,i)=>{writes++;roles[i]=to;},follow));
  };
  scan("false");scan("false");Check(writes==0&&roles[2]=="headset","preserve separate communications by default");
  follow=true;r.Invalidate();scan("false");
  Check(writes==1&&roles[2]=="monitor","opt in after monitor switch");
  scan("true");scan("false");
  Check(writes==4&&roles[2]=="headset","wait for confirmed power-off before switching calls");
  scan("true");scan("false");scan("false");
  Check(writes==7&&roles[2]=="monitor","confirmed off returns music and incoming speech to monitor");
  roles[2]="manual";scan("false");scan("false");
  Check(writes==7&&roles[2]=="manual","manual selection remains until a real transition");
  outputs.Remove("monitor");scan("true");scan("false");scan("false");
  Check(writes==10&&roles[2]=="headset","no write to missing speakers");
  outputs["monitor"]="Monitor";scan("false");
  Check(writes==13&&roles[2]=="monitor","recover when monitor returns");
 }
 static void Pair(){
  var c=new Config();
  c.ChooseHead("privateA","Logitech G522",false);c.ChooseHead("privateB","Logitech G935",true);
  c.Speakers.Choose("privateS","Desktop speakers");c.Enabled=true;
  var s=new SharedSettings{Mic=new[]{true,true},Volume=new[]{33,34},Gain=new[]{100,150}};
  s.Populate(c,new Dictionary<string,string>());
  var outputs=new Dictionary<string,string>{{"privateA","G522"},{"privateB","G935"},{"privateS","Desktop speakers"}};
  var raw=new Dictionary<string,string>();
  long now=0;var r=new Router(()=>now);var diag=new Stability();int writes=0;string target="";
  var a=c.Heads[0];var b=c.Heads[1];
  Action<string,string> scan=(v,w)=>{
   now+=1400;raw[Detector.G522]=v;raw[Detector.G935]=w;
   r.Evaluate(c,outputs,raw,id=>{writes++;target=id;});
   diag.Scan(c,s,r,raw,outputs,500);
  };
  scan("false","false");Check(!r.CanHold(a,b),"never start on checking");
  scan("false","true");Check(target==b.Id,"guest only");
  int independent=writes;
  for(int j=0;j<20;j++){
   scan("false",j%2==0?"false":"Receiver check unavailable.");
   Check(r.State(a)=="Off"&&r.State(b)=="Checking"&&!r.CanHold(a,b),"screenshot state has no sharing");
   scan("false","true");
  }
  Check(writes==independent&&target==b.Id,"single G935 playback unchanged");
  scan("true","true");
  foreach(string miss in new[]{"false","","Receiver check unavailable.","Receiver check timed out."}){
   foreach(bool main in new[]{true,false}){
    scan(main?miss:"true",main?"true":miss);
    Check(r.Confirming&&r.CanHold(a,b),"recheck one missed USB reading");
    s.Mic[0]=s.Mic[1]=s.Talk=s.SendVoice=true;
    var mix=new SharedLevels(s,r.State(a),r.State(b),r.CanHold(a,b)).PlaybackOnly;
    Check(mix!=null&&mix.Second&&mix.Vol2==34&&!mix.Mic1&&!mix.Mic2&&!mix.Send&&!mix.Talk,"playback only");
    scan("true","true");
    Check(!r.CanHold(a,b)&&!r.Confirming,"return to normal");
   }
  }
  for(int n=0;n<4;n++)scan("true","false");
  Check(!r.CanHold(a,b)&&r.State(b)=="Off"&&target==a.Id,"confirmed shutdown");
  scan("true","true");scan("true","");scan("true","");
  Check(!r.CanHold(a,b)&&r.State(b)=="Unknown","no repeated unknown");
  scan("true","true");scan("true","Waiting for receiver");
  Check(!r.CanHold(a,b),"no hold on missing USB receiver");
  scan("true","true");outputs.Remove(b.Id);scan("true","false");
  Check(!r.CanHold(a,b),"no hold after endpoint removal");
  diag.Begin(true);diag.AudioState(true,true,0,0,false);diag.AudioState(true,true,0,0,false);
  diag.AudioState(true,false,2,195,false);diag.AudioState(true,false,2,195,false);
  string report=diag.Report();
  Check(!report.Contains("private")&&!report.Contains("Logitech")&&!report.Contains("Desktop speakers")&&!report.Contains("timed out."),"no identifiers or raw payloads");
  Check(report.Contains("Playback holds: 1")&&report.Contains("Longest: 195")&&report.Contains("or more): 2"),"track transitions once");
  diag.AudioState(true,true,2,195,false,3);diag.AudioState(true,true,2,195,false,1);
  diag.AudioState(true,true,2,195,false);diag.AudioState(true,true,2,195,false);
  diag.AudioState(true,false,2,195,false);diag.AudioState(true,true,2,195,false,3);
  diag.AudioState(true,false,2,195,false);
  Check(diag.Report().Contains("Local mic pauses during USB rechecks: 1"),"count each full pause once, exclude recovery");
  diag.Clear();
  Check(diag.Report().Contains("Local mic pauses during USB rechecks: 0"),"clear observed pause count");
  for(int i=0;i<612;i++)diag.Note("Item "+i+"!");
  report=diag.Report();
  Check(report.Contains("Item 611!")&&report.Contains("Item 12!")&&!report.Contains("Item 11!"),"bounded events");
 }
 static void History(){
  var d=new Stability();ReportHistory.Clear();
  for(int n=0;n<=1231;n++){
   if(n==0||n==1||n==599||n==600||n==601||n==1200||n==1231){
    string report=d.Report();
    string again=d.Report();
    Check(again.Substring(again.IndexOf("CURRENT SESSION",StringComparison.Ordinal))==report.Substring(report.IndexOf("CURRENT SESSION",StringComparison.Ordinal)),"report preserves data");
    int from=Math.Max(0,n-600),index=from;
    foreach(string row in report.Split(new[]{'\n'})){
     int start=row.IndexOf("history-",StringComparison.Ordinal);
     if(start<0)continue;
     Check(row.Substring(start).TrimEnd(new[]{'\r'})=="history-"+index,"order after wrap");
     index++;
    }
    Check(index==n,"history length at "+n);
   }
   d.Note("history-"+n);
  }
 }
 static void ReportPreview(){
  foreach(string single in new[]{null,"","  \r\n\t","event","event\n","event\r\n\r\n"})
   Check(ReportDialog.LastLineStart(single)==0,"empty or single line report");
  foreach(string end in new[]{"\r\n","\n","\r"}){
   string prefix=new string('x',70000)+end;
   string preview=prefix+"  latest issue"+end+end+"  ";
   Check(ReportDialog.LastLineStart(preview)==prefix.Length,"long preview with blank lines");
  }
  ReportHistory.Clear();
  var d=new Stability();
  Check(!ReportDialog.TryAction(d,delegate{throw new MissingMethodException("private error details");}),"report callback isolated");
  Check(ReportDialog.TryAction(d,delegate{d.Note("after recovery");}),"report action after failure");
  string report=d.Report();
  Check(report.Contains("Diagnostic report")&&report.Contains("MissingMethodException")&&!report.Contains("private error details"),"safe report failure log");
  Check(report.Substring(ReportDialog.LastLineStart(report)).Contains("after recovery"),"show latest real event");
 }
 static void Dropouts(){
  var c=new Config();
  c.ChooseHead("a","Logitech G522",false);
  c.ChooseHead("b","Logitech G935/G933s",true);
  c.Speakers.Choose("s","Desktop speakers");c.Enabled=true;
  var outputs=new Dictionary<string,string>{{"a","G522"},{"b","G935"},{"s","Desktop speakers"}};
  var raw=new Dictionary<string,string>{{Detector.G522,"false"}};
  long now=0;
  var route=new Router(()=>now);
  var writes=new List<string>();
  var diag=new Stability();var pair=new SharedSettings();
  pair.Populate(c,new Dictionary<string,string>());
  var a=c.Heads[0];var b=c.Heads[1];
  Action<int,string> scan=(delta,value)=>{
   now+=delta;raw[Detector.G935]=value;
   route.Evaluate(c,outputs,raw,writes.Add);
   diag.Scan(c,pair,route,raw,outputs,20);
  };
  scan(0,"true");scan(1000,"true");
  for(int iteration=0;iteration<40;iteration++){
   scan(900,"false");scan(150,"false");scan(900,"true");
   Check(writes.Count==1&&writes[0]=="b"&&route.State(b)=="On","two false readings must not play on speakers");
  }
  scan(600,"false");
  Check(!route.CanHold(a,b)&&route.CanExtend(a,b,true)&&!route.CanExtend(a,b,false),"manual guest can keep PC sound without starting auto");
  for(int i=1;i<=39;i++)scan(100,"false");
  scan(99,"false");
  Check(route.CheckingG935&&writes.Count==1,"even 41 fast replies cannot shorten the time guard");
  scan(1,"true");scan(100,"false");scan(2100,"false");scan(2100,"false");
  Check(writes.Count==1&&route.State(b)=="Checking","three slow readings are not enough");
  scan(0,"Receiver check timed out.");scan(1000,"false");scan(1100,"false");scan(1100,"false");scan(1100,"false");
  Check(writes.Count==1&&route.CheckingG935,"an error resets the time window");
  scan(6500,"false");
  Check(writes.Count==1&&route.CheckingG935,"long pause breaks continuity");
  scan(1000,"false");scan(1000,"false");scan(1999,"false");
  Check(writes.Count==1,"do not switch a millisecond early");
  scan(1,"false");scan(100,"false");
  Check(route.State(b)=="Off"&&String.Join(",",writes)=="b,s","sustained shutdown triggers exactly one fallback");
  diag.ObserveDefaults(c,pair,"s","s","b");diag.ObserveDefaults(c,pair,"private-endpoint","b","b");
  var report=diag.Report();
  Check(report.Contains("off confirmed")&&report.Contains("console speakers, media speakers")&&report.Contains("console other, media GUEST")&&!report.Contains("private-endpoint"),"separate anonymous Windows and probe events");
  scan(1000,"true");Check(writes.Count==3&&writes[2]=="b","positive response returns immediately");
  scan(100,"false");scan(1000,"false");scan(1000,"false");
  outputs.Remove("b");scan(1000,"Waiting for receiver");
  Check(writes.Count==3&&!route.CanExtend(a,b,true),"unplug requires independent confirmation");
  scan(150,"Waiting for receiver");Check(writes.Count==4&&writes[3]=="s","actual unplug still fast");
  outputs["b"]="G935";scan(100,"true");scan(100,"Waiting for receiver");scan(5000,"Waiting for receiver");
  Check(route.State(b)=="Unknown"&&writes.Count==5&&writes[4]=="b","missing receiver with available endpoint never authorizes speakers");
  scan(100,"true");raw[Detector.G522]="true";scan(100,"true");
  Check(writes.Count==6&&writes[5]=="a","G522 on without delay");
  raw[Detector.G522]="false";scan(150,"true");scan(150,"true");
  Check(writes.Count==7&&writes[6]=="b","G522 power-off keeps fast two-reading rule");
  route.Reset();writes.Clear();
  scan(0,"false");scan(1000,"false");scan(1000,"false");scan(1000,"false");
  Check(writes.Count==0&&route.CheckingG935&&!route.CanExtend(a,b,true),"protect cold start without starting playback");
  scan(999,"true");
  Check(writes.Count==1&&writes[0]=="b","cold start recovery");
 }
 static void PlaybackGrace(){
  var s=new SharedSettings{Phones=new[]{"a","b"},Mics=new[]{"c","d"},Mic=new[]{true,true},Volume=new[]{33,34}};
  long unit=System.Diagnostics.Stopwatch.Frequency;
  var pair=new SharedLevels(s,"On","On");
  var slow=new SharedLevels(s,"On","Checking",true,true);
  var alone=new SharedLevels(s,"Off","Checking",false,true);
  var fast=new SharedLevels(s,"Checking","On",true);
  var devices=new SharedDevices(s,"s");
  foreach(var l in new[]{slow,alone,fast}){
   var p=l.PlaybackOnly;
   Check(p!=null&&p.Second&&p.Vol2==34&&!p.Mic1&&!p.Mic2&&!p.Talk&&!p.Speakers&&!p.Send,"hold without microphones or speaker fallback");
  }
  // No worker is started. Exercise the real session's poll and repaint logic.
  var worker=new SharedSession(devices,true,true);
  worker.UpdateAt(pair,true,unit);
  worker.UpdateAt(slow,true,2*unit);
  Check(!worker.Holding,"no grace before stream starts");
  worker.Running=true;
  worker.UpdateAt(pair,true,3*unit);worker.UpdateAt(slow,true,4*unit);
  for(int k=5;k<=10;k++){
   worker.UpdateAt(slow,true,k*unit);
   worker.UpdateAt(slow,false,k*unit+unit/8);
   Check(worker.Holding,"hold over repeated rechecks");
  }
  worker.UpdateAt(slow,true,11*unit);
  Check(!worker.Holding,"6.5 second absolute limit on PC-only hold");
  worker.UpdateAt(slow,true,12*unit);Check(!worker.Holding,"no rearm without confirmation");
  worker.UpdateAt(pair,true,13*unit);worker.UpdateAt(fast,true,14*unit);
  Check(worker.Holding,"short hold for other sensors");
  worker.UpdateAt(fast,false,16*unit);Check(!worker.Holding,"normal hold expires on repaint");
  worker.UpdateAt(pair,true,17*unit);worker.UpdateAt(slow,true,18*unit);worker.UpdateAt(pair,true,19*unit);
  Check(!worker.Holding,"recovery without stale gate");
  worker.UpdateAt(slow,true,20*unit);worker.UpdateAt(new SharedLevels(s,"On","Waiting"),true,21*unit);
  Check(!worker.Holding,"no grace after output disappears");
  var manual=new SharedSession(devices,false,false){Running=true};
  manual.UpdateAt(new SharedLevels(s,"Off","On"),true,unit);manual.UpdateAt(alone,true,2*unit);
  Check(manual.Holding,"guest-only manual stream survives G935 recheck");
  manual.Stop();manual.UpdateAt(alone,false,3*unit);
  Check(!manual.Holding,"explicit stop always wins");
 }
 static void VoiceGrace(){
  var s=new SharedSettings{Phones=new[]{"main","guest"},Mics=new[]{"a","b"},Mic=new[]{true,true},GuestPid=SharedSettings.MirrorMain};
  var devices=new SharedDevices(s,"s");
  var pair=new SharedLevels(s,"On","On");
  s.Disarm();
  var check=new SharedLevels(s,"On","Checking",true,true,true);
  long t=System.Diagnostics.Stopwatch.Frequency;
  var w=new SharedSession(devices,true,true){Running=true,OpenMics=3};
  w.UpdateAt(check,true,t);
  Check(w.ContinuingMics==0,"cannot start on a recheck");
  w.UpdateAt(pair,true,2*t);w.UpdateAt(check,true,3*t);
  var held=w.CurrentAt(3*t);
  Check(held.ContinueOnly&&held.Talk&&held.Mic1&&held.Mic2&&!held.Send&&w.ContinuingMics==3,"local only");
  w.UpdateAt(check,true,4*t);w.UpdateAt(check,false,5*t);
  Check(w.CurrentAt(8*t-1).ContinueOnly,"hold to the last tick before five seconds");
  Check(w.CurrentAt(8*t)==check.PlaybackOnly&&w.ContinuingMics==0,"audio thread expires local mics at five seconds without a poll");
  w.UpdateAt(check,true,8*t+t/4);Check(w.ContinuingMics==0,"repeated readings cannot renew");
  w.UpdateAt(pair,true,9*t);w.UpdateAt(check,true,10*t);
  long now=14*t+t/2;
  s.Gain[1]=0;w.UpdateAt(new SharedLevels(s,"On","Checking",true,true,true),false,now);
  Check(w.ContinuingMics==1,"mute guest during check");
  s.Gain[1]=100;w.UpdateAt(check,false,now);
  Check(w.ContinuingMics==1,"cannot unmute until confirmed");
  w.OpenMics=0;w.UpdateAt(check,true,now);w.OpenMics=3;w.UpdateAt(check,false,now);
  Check(w.ContinuingMics==0,"lost input cannot restart");
  foreach(var invalid in new[]{new SharedLevels(s,"On","Checking",true,true,false),
    new SharedLevels(s,"On","Checking",true,false,false),new SharedLevels(s,"Checking","Checking",true,true,true),
    new SharedLevels(s,"On","Off"),new SharedLevels(s,"On","Waiting")}){
   w.UpdateAt(pair,true,now+=t);w.UpdateAt(check,true,now+=t);w.UpdateAt(invalid,true,now+=4*t);
   Check(w.ContinuingMics==0,"no local hold on missing consent, different sensor, both uncertain or device loss");
  }
  w.UpdateAt(pair,true,now+=t);w.UpdateAt(new SharedLevels(s,"On","Checking",true,false,true),true,now+=t);
  Check(w.CurrentAt(now+t).ContinueOnly,"single missed G935 reply on an established pair");
  Check(!w.CurrentAt(now+2*t).ContinueOnly&&w.ContinuingMics==0,"missed reply expires with short playback hold");
  s.Voice=new Bridge("send","return","Input","Output",false);
  Check(new SharedLevels(s,"On","Checking",true,true,true).EligibleMics==0,"no continuation with a bridge");
  s.Voice=null;
  w.UpdateAt(pair,true,now+=3*t);w.UpdateAt(new SharedLevels(s,"Checking","On",true,true,true),true,now+=t);
  Check(w.ContinuingMics==3,"G935 on MAIN");
  w.Stop();Check(w.CurrentAt(now).Mic1==false&&w.ContinuingMics==0,"stop overrides grace");
 }
 static void RecordedG935Checks(){
  // Relative poll times (ms). Four delayed recoveries followed by a
  // real power-off. A positive final result must not need a mic restart.
  int[][] checks={new[]{0,899,1799,2704},new[]{0,890,1762,2666},new[]{0,903,1785,2658,3567},
    new[]{0,910,1785,2691,3582,4495},new[]{0,901,1791,2687,3589,4539}};
  var c=new Config();
  c.ChooseHead("a","Logitech G522",false);c.ChooseHead("b","Logitech G935/G933s",true);
  c.Speakers.Choose("s","Speakers");c.Enabled=true;
  var a=c.Heads[0];var b=c.Heads[1];
  var outputs=new Dictionary<string,string>{{"a","G522"},{"b","G935"},{"s","Speakers"}};
  var inputs=new Dictionary<string,string>{{"one","G522 microphone"},{"two","G935 microphone"}};
  var s=new SharedSettings{Phones=new[]{"a","b"},Mics=new[]{"one","two"},GuestPid=SharedSettings.MirrorMain};
  var consent=new MicConsent();
  Check(consent.Validation(s,c,inputs)==null&&consent.Enable(s),"review local pair");
  for(int i=0;i<checks.Length;i++){
   long ms=1000,t=System.Diagnostics.Stopwatch.Frequency;
   var r=new Router(()=>ms);var rule=new AutoShare();rule.Enable("a","b");
   var raw=new Dictionary<string,string>{{Detector.G522,"true"},{Detector.G935,"true"}};
   r.Evaluate(c,outputs,raw,id=>{});
   consent.Apply(s,r.State(a),r.State(b),inputs);
   var w=new SharedSession(new SharedDevices(s,"s"),true,true){Running=true,OpenMics=3};
   w.UpdateAt(new SharedLevels(s,r.State(a),r.State(b)),true,t);
   for(int j=0;j<checks[i].Length;j++){
    ms=2000+checks[i][j];long tick=ms*t/1000;
    bool last=j==checks[i].Length-1,off=last&&i==checks.Length-1,recovered=last&&!off;
    if(j>0)Check(w.CurrentAt(tick-1).ContinueOnly&&w.ContinuingMics==3,"no pause between receiver polls");
    raw[Detector.G935]=recovered?"true":"false";
    r.Evaluate(c,outputs,raw,id=>{});
    consent.Apply(s,r.State(a),r.State(b),inputs);
    bool hold=r.CanHold(a,b),extended=r.CanExtend(a,b,false);
    w.UpdateAt(new SharedLevels(s,r.State(a),r.State(b),hold,extended,hold&&consent.CanContinue(s,c,inputs)),true,tick);
    var plan=w.CurrentAt(tick);
    var action=rule.Poll(r.State(a),r.State(b),true,false,ms,w.Holding&&extended);
    if(off)Check(action==AutoAction.Stop&&r.State(b)=="Off"&&!w.Holding&&!plan.Mic1&&!plan.Mic2&&w.ContinuingMics==0,
      "confirmed shutdown cancels both mics before the five-second cap");
    else Check(action==AutoAction.None&&plan.Mic1&&plan.Mic2&&!plan.Send&&plan.ContinueOnly==!recovered,
      "approved local mics survive delayed G935 replies");
   }
  }
 }
 static void ReportAndJack(){
  ReportHistory.Clear();
  var c=new Config();c.ChooseHead("private-usb","Logitech G522",false);
  c.Speakers.Choose("private-jack","Reproduktory (Realtek Audio)");c.Enabled=true;
  var outputs=new Dictionary<string,string>{{"private-usb","G522"},{"private-jack","Reproduktory (Realtek Audio)"}};
  var raw=new Dictionary<string,string>();
  var writes=new List<string>();long now=0;var r=new Router(()=>now);
  var s=new SharedSettings();s.Populate(c,new Dictionary<string,string>());
  var d=new Stability();d.Settings(c,s,true,false,false,true,false);
  foreach(var power in new[]{"false","false","true","false","false"}){
   now+=1000;raw[Detector.G522]=power;r.Evaluate(c,outputs,raw,writes.Add);
   d.Scan(c,s,r,raw,outputs,300);
  }
  Check(String.Join(",",writes)=="private-jack,private-usb,private-jack","motherboard speakers follow USB headset");
  d.ObserveDefaults(c,s,"private-jack","private-usb","private-other");
  d.Problem("Load",new InvalidOperationException("private-email@example.invalid"));
  var w=new SharedSession(new SharedDevices(s,"private-jack")){FirstIssue="private text",MainErrors=1,MainCode=unchecked((int)0x88890004)};
  d.Worker(w);d.Note("User marked an issue");
  string report=d.Report();
  Check(report.Contains("0x88890004")&&report.Contains("InvalidOperationException")&&report.Contains("User marked an issue")&&
        report.Contains("console speakers, media MAIN, communications other")&&report.Contains("Include calls off")&&
        report.Contains("Auto switch on")&&report.Contains("MAIN retry on"),"full diagnostic snapshot");
  Check(!report.Contains("private")&&!report.Contains("Realtek")&&!report.Contains("example.invalid"),"no endpoint names, IDs or error payload");
  w.GuestPacketGaps=1;w.GuestPacketMax=125;w.GapMask=2;
  w.DuckFailed=true;w.DuckCode=unchecked((int)0x88890001);
  d.Worker(w);d.Worker(w);w.GapMask=0;w.GuestPacketMax=330;d.Worker(w);
  report=d.Report();
  Check(report.Contains("Waiting: GUEST")&&report.Contains("Longest 0 / 330 ms | Waiting: none"),"missing GUEST packets and recovery");
  Check(report.Contains("0x88890001")&&report.IndexOf("0x88890001",StringComparison.Ordinal)==report.LastIndexOf("0x88890001",StringComparison.Ordinal),"one mixer warning");
 }
 public static int Run(){passed=0;Roles();Calls();Pair();History();ReportPreview();Dropouts();PlaybackGrace();VoiceGrace();RecordedG935Checks();ReportAndJack();return passed;}
}
