// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using Microsoft.Win32;

// UI-thread counters plus a bounded log of controlled, non-identifying events.
// Never pass raw exception messages, user input, files, apps or endpoint names.
sealed class Stability {
 string last="",lastAudio="",lastDefaults="",lastMode="",lastDevices="",lastLevels="",lastMic="";
 int scans,holds,retries,outputGaps,maxGap,observedGaps,errors,mainErr,guestErr,mainGaps,guestGaps;
 bool holding,duckError,retainedMics;
 int micPauses;
 int lastWait,mainHoles,guestHoles;
 string packets="",duckStatus="";
 readonly Stopwatch elapsed=Stopwatch.StartNew();
 public void Note(string code){ReportHistory.Record(code);}
 public void Problem(string phase,Exception ex){
  errors++;Note("ERROR "+phase+" / "+ex.GetBaseException().GetType().Name+" / 0x"+ex.GetBaseException().HResult.ToString("X8"));
 }
 static string Flag(bool b){return b?"on":"off";}
 static string Device(Headset h){
  if(h==null)return "unset";
  string kind=Config.Same(h.Sensor,Detector.G935)?"G935 USB":Config.Same(h.Sensor,Detector.G522)?"G522 USB":
   Config.Same(h.Sensor,"046d:0a5b")?"G933 USB":h.Sensor==""?"Windows":"other USB";
  return kind+(h.Locked?" locked":"");
 }
 void Change(ref string lastValue,string message){
  if(lastValue==message)return;
  lastValue=message;Note(message);
 }
 public void Settings(Config c,SharedSettings s,bool start,bool together,bool mics,bool speakers,bool failed,bool includeCalls=false){
  Change(ref lastMode,"Auto switch "+Flag(c.Enabled)+" | Auto share "+Flag(together)+" | Auto mics "+Flag(mics)+
   " | Include calls "+Flag(includeCalls)+" | Start with Windows "+Flag(start)+" | Settings "+(failed?"save failed":"OK"));
  Change(ref lastDevices,"Saved headsets "+c.Heads.Count+" | MAIN "+Device(s.GetHead(c,0))+" | GUEST "+Device(s.GetHead(c,1))+
   " | Speakers "+(c.Speakers.Id==""?"unset":speakers?"available":"offline")+(c.Speakers.Locked?" locked":""));
  Change(ref lastLevels,"Mic gain "+s.Gain[0]+"/"+s.Gain[1]+"% | Listen "+s.Volume[0]+"/"+s.Volume[1]+
   "% | Lower PC "+s.Duck+"% | Guest source "+(s.GuestPid==SharedSettings.MirrorMain?"mirror":s.GuestPid==0?"PC":s.GuestPid>0?"one app":"partner")+
   " | Chat feed "+Flag(s.SendVoice&&s.Voice!=null));
 }
 static string Mask(int mask){return mask==3?"both":mask==1?"MAIN":mask==2?"GUEST":"none";}
 public void Worker(SharedSession s){
  if(s.DuckFailed&&!duckError){
   errors++;duckError=true;Note("ERROR App volume control / 0x"+s.DuckCode.ToString("X8"));
  }
  // Aggregate only. Never log when individual people speak.
  duckStatus="App volume control: "+(s.DuckFailed?"check mixer":s.DuckCount>0?"apps matched":"idle or no matching apps");
  int pending=s.GapMask;
  packets="Mic packet gaps (80 ms or more): MAIN "+s.MainPacketGaps+" / GUEST "+s.GuestPacketGaps+
    " | Longest "+s.MainPacketMax+" / "+s.GuestPacketMax+" ms | Waiting: "+Mask(pending);
  if(lastWait!=pending||mainHoles!=s.MainPacketGaps||guestHoles!=s.GuestPacketGaps){
   lastWait=pending;mainHoles=s.MainPacketGaps;guestHoles=s.GuestPacketGaps;Note(packets);
  }
  Change(ref lastMic,"Open mic streams: "+Mask(s.OpenMics)+" | Mirror "+Flag(s.Mirroring)+
   " | MAIN retry "+Flag(s.FirstIssue!="")+" | GUEST retry "+Flag(s.SecondIssue!=""));
  if(s.MainErrors!=mainErr){mainErr=s.MainErrors;errors++;Note("ERROR MAIN mic #"+mainErr+" / 0x"+s.MainCode.ToString("X8"));}
  if(s.GuestErrors!=guestErr){guestErr=s.GuestErrors;errors++;Note("ERROR GUEST mic #"+guestErr+" / 0x"+s.GuestCode.ToString("X8"));}
  if(s.MainGaps!=mainGaps||s.GuestMicGaps!=guestGaps){
   mainGaps=s.MainGaps;guestGaps=s.GuestMicGaps;
   Note("Capture discontinuities: MAIN "+mainGaps+" / GUEST "+guestGaps);
  }
  if(s.Done&&(s.FailureCode!=0||s.Error!="")){
   errors++;Note("ERROR sharing ended / "+(s.FailureCode==0?"check audio defaults":"0x"+s.FailureCode.ToString("X8")));
  }
 }
 static string Input(Headset h,string state,IDictionary<string,string> raw,IDictionary<string,string> outputs){
  if(h==null)return "-";
  string result;
  string status=h.Sensor==""?"Windows":
   !raw.TryGetValue(h.Sensor,out result)?"no result":
   result=="true"?"positive":result=="false"?"negative":result=="Waiting for receiver"?"USB missing":
   result=="Receiver check timed out."?"timeout":result=="Receiver check incomplete."?"incomplete":
   result=="Could not run HeadsetControl.exe."?"helper launch failed":
   result=="Check the bundled HeadsetControl.exe file."?"helper verification failed":
   result=="Receiver check unavailable."?"probe unavailable":"no result";
  return state+" ("+status+(outputs.ContainsKey(h.Id)?"":", output missing")+")";
 }
 public void Scan(Config c,SharedSettings pair,Router router,IDictionary<string,string> raw,IDictionary<string,string> outputs,long ms){
  scans++;
  Headset a=pair.GetHead(c,0),b=pair.GetHead(c,1);
  string message="MAIN "+Input(a,a==null?"-":router.State(a),raw,outputs)+
    "  GUEST "+Input(b,b==null?"-":router.State(b),raw,outputs);
  if(router.Confirming)retries++;
  if(message!=last||ms>=3000){
   Note(message+"   "+ms+" ms");last=message;
  }
  if(!String.IsNullOrEmpty(router.G935Check))Note(router.G935Check);
 }
 static string Label(Config c,SharedSettings pair,string target){
  if(String.IsNullOrEmpty(target))return "unavailable";
  return Config.Same(target,c.Speakers.Id)?"speakers":Config.Same(target,pair.Phones[0])?"MAIN":
    Config.Same(target,pair.Phones[1])?"GUEST":"other";
 }
 public void ObserveDefaults(Config c,SharedSettings pair,string console,string media,string calls){
  string line="Windows defaults: console "+Label(c,pair,console)+", media "+Label(c,pair,media)+
    ", communications "+Label(c,pair,calls);
  if(lastDefaults!=line){Note(line);lastDefaults=line;}
 }
 public void Route(Config c,SharedSettings pair,string target){
  Note("Standard playback target: "+Label(c,pair,target));
 }
 public void Begin(bool automatic){
  lastWait=mainHoles=guestHoles=0;duckError=false;packets=duckStatus="";
  observedGaps=mainErr=guestErr=mainGaps=guestGaps=0;lastAudio=lastMic="";holding=retainedMics=false;Note(automatic?"Starting Auto share":"Starting manual sharing");
 }
 public void AudioState(bool running,bool hold,int gaps,int peak,bool micRetry,int continuing=0){
  if(hold&&!holding)holds++;
  // Closing a stream intentionally during a power recheck cannot show
  // up as a packet gap. Count observed transitions separately from gaps.
  if(hold&&retainedMics&&continuing==0)micPauses++;
  retainedMics=hold&&continuing!=0;
  holding=hold;
  string message=hold?"Rechecking USB / continuing local mics: "+Mask(continuing):running?"Sharing active":"Sharing paused or preparing";
  if(micRetry)message+=" (mic retry)";
  if(lastAudio!=message){lastAudio=message;Note(message);}
  if(gaps>observedGaps){
   outputGaps+=gaps-observedGaps;observedGaps=gaps;maxGap=Math.Max(maxGap,peak);
   Note("Guest write gaps this session: "+gaps+"   longest "+peak+" ms");
  }
 }
 static string Number(string key,string name){
  try{
   int n;
   string value=Convert.ToString(Registry.GetValue(key,name,null));
   if(int.TryParse(value,out n)&&n>0)return n.ToString();
  }catch(Exception){}
  return "unavailable";
 }
 public string Report(){
  var report=new StringBuilder("SoundFlip 3.0.1   |   "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" local time\r\n");
  report.AppendLine("Windows build "+Number(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber")+
   "   |   .NET Framework release "+Number(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release")+
   "   |   Process "+(IntPtr.Size*8)+" bit");
  report.AppendLine("Runtime "+elapsed.Elapsed.ToString(@"d\.hh\:mm\:ss")+"   |   History "+(ReportHistory.Persistent?"local file":"memory only"));
  report.AppendLine();
  report.AppendLine("CURRENT SESSION");
  foreach(var line in new[]{lastMode,lastDevices,lastLevels,last,lastDefaults,lastAudio,lastMic,packets,duckStatus})
   if(!String.IsNullOrEmpty(line))report.AppendLine(line);
  report.AppendLine("Scans: "+scans+"   Rechecks: "+retries+"   Playback holds: "+holds+"   Reported errors: "+errors);
  report.AppendLine("Local mic pauses during USB rechecks: "+micPauses);
  report.AppendLine("Guest write gaps (60 ms or more): "+outputGaps+"   Longest: "+maxGap+" ms");
  report.AppendLine("USB readings and stream counters cannot verify what a listener heard.");
  report.AppendLine("Apps with their own playback device can ignore Windows defaults.");
  report.AppendLine();
  report.AppendLine("RECENT EVENTS   |   Latest 600, oldest first");
  report.Append(ReportHistory.Read());
  return report.ToString();
 }
 public void End(){
  lastMic="Open mic streams: none";lastAudio="Sharing stopped";holding=retainedMics=false;
 }
 public void Clear(){
  scans=holds=retries=outputGaps=maxGap=errors=micPauses=0;retainedMics=false;
  last=lastDefaults=lastMode=lastDevices=lastLevels=lastMic=lastAudio=packets=duckStatus="";
  if(!ReportHistory.Clear())throw new System.IO.IOException("History file unavailable");
 }
}
