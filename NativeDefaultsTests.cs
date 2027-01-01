// SPDX-License-Identifier: MIT
using System;

// Exercise startup, rollback, external switches and device loss without
// touching the real Windows sound configuration.
internal static class NativeDefaultsTests {
 sealed class Fake {
  internal string[,] ids={{"out0","out1","out2"},{"mic0","mic1","mic2"}};
  internal int[] reads=new int[2],writes=new int[2];
  internal bool linked,allLinked;
  internal int failRead=-1,failBefore=-1,failAfter=-1,ignore=-1,blockReadAfter=-1;
  internal Fake(bool link=false){
   linked=link;
   if(link){ids[0,1]=ids[0,0];ids[1,1]=ids[1,0];}
  }
  internal string Read(int role,int flow){
   reads[flow]++;
   if(failRead==flow*3+role)throw new Exception("Unavailable endpoint");
   return ids[flow,role];
  }
  internal void Write(string id,int role){
   int flow=id.StartsWith("mic",StringComparison.OrdinalIgnoreCase)?1:0;
   int slot=flow*3+role;
   writes[flow]++;
   if(failBefore==slot)throw new Exception("Could not switch");
   if(ignore==slot)return;
   ids[flow,role]=id;
   if(linked&&role<2)ids[flow,1-role]=id;
   if(allLinked)ids[flow,0]=ids[flow,1]=ids[flow,2]=id;
   if(blockReadAfter==slot)failRead=slot;
   if(failAfter==slot)throw new Exception("Failed after switching");
  }
  internal NativeDefaults Snapshot(bool mic){return new NativeDefaults(mic,Read,Write);}
  internal bool All(int flow,string id){return ids[flow,0]==id&&ids[flow,1]==id&&ids[flow,2]==id;}
  internal bool Original(){
   for(int f=0;f<2;f++)for(int r=0;r<3;r++)
    if(ids[f,r]!=(f==0?"out":"mic")+(linked&&r==1?0:r))return false;
   return true;
  }
 }
 static int passed;
 static void Check(bool success,string label){
  if(!success)throw new Exception("Windows defaults: "+label);
  passed++;
 }
 static void Fails(Action action,string label){
  try{action();}catch(InvalidOperationException e){Check(!String.IsNullOrWhiteSpace(e.Message),label);return;}
  throw new Exception("Expected a failure: "+label);
 }
 static void PlaybackOnly(){
  var f=new Fake();var n=f.Snapshot(false);
  Check(f.reads[0]==3&&f.reads[1]==0&&f.writes[0]==0,"snapshot before changes");
  Fails(delegate{n.Recording("micX");},"mic needs permission");
  Fails(delegate{n.Playback(" ");},"empty selection");
  n.Playback("out0");n.Verify();
  Check(f.writes[0]==2&&f.All(0,"out0"),"skip role already selected");
  n.Playback("OUT0");n.Verify();
  Check(f.writes[0]==2,"case-insensitive IDs");
  n.Playback("outY");n.Verify();
  Check(f.All(0,"outY"),"second change");
  Check(n.Restore()==""&&f.Original(),"return to first snapshot");
  Check(n.Restore()==""&&f.writes[0]==8,"repeat restore is a no-op");
  Fails(delegate{n.Playback("outQ");},"closed session");
  Check(f.reads[1]==0&&f.writes[1]==0,"no capture reads or writes");
 }
 static void Changes(bool linked){
  var f=new Fake(linked);var n=f.Snapshot(true);
  Check(f.reads[0]==3&&f.reads[1]==3&&f.writes[0]+f.writes[1]==0,"snapshot all roles");
  n.Playback("outX");n.Recording("micX");n.Verify();
  Check(f.All(0,"outX")&&f.All(1,"micX"),"all six roles set");
  Check(f.writes[0]==(linked?2:3)&&f.writes[1]==f.writes[0],"linked roles written once");
  Check(n.Restore()==""&&f.Original(),"restore all six roles");
  for(int slot=0;slot<6;slot++){
   f=new Fake(linked);n=f.Snapshot(true);
   n.Playback("outX");n.Recording("micX");
   int flow=slot/3,role=slot%3;
   string external=flow==0?"outManual":"micManual";
   f.Write(external,role);
   Fails(n.Verify,"manual change detected");
   Check(n.Restore()=="","manual selection is not an error on release");
   Check(f.ids[flow,role]==external,"manual choice remains");
   f.Write((flow==0?"out":"mic")+(linked&&role==1?0:role),role);
   Check(f.Original(),"other roles restored independently");
  }
 }
 static void Partial(bool linked){
  for(int slot=0;slot<6;slot++)for(int mode=0;mode<4;mode++){
   if(linked&&slot%3==1)continue;
   var f=new Fake(linked);var n=f.Snapshot(true);
   if(mode==0)f.failBefore=slot;
   if(mode==1)f.failAfter=slot;
   if(mode==2)f.ignore=slot;
   if(mode==3)f.blockReadAfter=slot;
   Fails(delegate{n.Playback("outX");n.Recording("micX");},"partial write "+slot+"/"+mode);
   f.failRead=f.failBefore=f.failAfter=f.ignore=f.blockReadAfter=-1;
   Check(n.Restore()==""&&f.Original(),"partial rollback "+slot+"/"+mode);
  }
 }
 static void LinkedCommunications(){
  var f=new Fake(true){allLinked=true};
  f.ids[0,2]="out0";f.ids[1,2]="mic0";
  var n=f.Snapshot(true);
  n.Playback("outX");n.Recording("micX");n.Verify();
  Check(f.All(0,"outX")&&f.All(1,"micX"),"linked communications");
  Check(n.Restore()==""&&f.All(0,"out0")&&f.All(1,"mic0"),"restore linked communications");
  n=f.Snapshot(true);n.Playback("outX");n.Recording("micX");f.Write("micUser",2);
  Fails(n.Verify,"linked external change");
  Check(n.Restore()==""&&f.All(1,"micUser")&&f.All(0,"out0"),"preserve external linked defaults");
 }
 static void Automatic(){
  foreach(bool linked in new[]{false,true}){
   var f=new Fake(linked){failRead=2};
   Fails(delegate{new NativeDefaults(true,f.Read,f.Write,true);},"automatic recording blocked");
   var n=new NativeDefaults(false,f.Read,f.Write,true);
   Check(!n.StartPlayback("outMain",()=>false)&&f.writes[0]==0,"stop before first playback write");
   Fails(delegate{n.Recording("micX");},"automatic recording role denied");
   n.Playback("outMain");n.Verify();
   Check(f.ids[0,0]=="outMain"&&f.ids[0,1]=="outMain"&&f.ids[0,2]=="out2","automatic playback only");
   f.ids[0,2]="outCalls";n.Verify();
   Check(n.Restore()==""&&f.ids[0,2]=="outCalls","separate communications ignored");
   Check(f.ids[0,0]=="out0"&&f.ids[0,1]==(linked?"out0":"out1"),"automatic restore");
   Check(f.reads[1]==0&&f.writes[1]==0,"no automatic recording access");
  }
  var pending=new Fake();
  var partial=new NativeDefaults(false,pending.Read,pending.Write,true);
  Check(!partial.StartPlayback("outMain",()=>pending.writes[0]==0)&&pending.writes[0]==1,
   "stop before second Windows role");
  Check(partial.Restore()==""&&pending.Original(),"cancelled automatic startup restores owned role");
  var audio=new Fake(true);
  bool switchDuringRestore=false;
  var session=new NativeDefaults(false,delegate(int role,int flow){
   string id=audio.Read(role,flow);
   if(switchDuringRestore&&role==1){
    switchDuringRestore=false;audio.Write("outExternal",0);
   }
   return id;
  },audio.Write,true);
  session.Playback("outMain");
  switchDuringRestore=true;
  Check(session.Restore()==""&&audio.ids[0,0]=="outExternal"&&audio.ids[0,1]=="outExternal",
   "honor a new Windows route selected while reading a linked peer");
 }
 static void AutomaticCalls(){
  foreach(bool linked in new[]{false,true}){
   var f=new Fake(linked);
   Fails(delegate{new NativeDefaults(true,f.Read,f.Write,true,true);},"call playback grants no mic permission");
   var n=new NativeDefaults(false,f.Read,f.Write,true,true);
   n.Playback("outMain");n.Verify();
   Check(f.All(0,"outMain")&&f.writes[0]==(linked?2:3),"opt-in playback includes calls");
   n.Playback("outMain");
   Check(f.writes[0]==(linked?2:3),"no repeated communications writes");
   Check(n.Restore()==""&&f.Original()&&f.reads[1]+f.writes[1]==0,"opt-in restores outputs only");
   n=new NativeDefaults(false,f.Read,f.Write,true,true);
   n.Playback("outMain");f.Write("outExternal",2);n.Verify();n.Playback("outNew");
   Check(f.ids[0,2]=="outExternal"&&n.Restore()==""&&f.ids[0,2]=="outExternal","leave manual communications change alone");
  }
  var linkedAll=new Fake(true){allLinked=true};linkedAll.ids[0,2]="out0";
  var session=new NativeDefaults(false,linkedAll.Read,linkedAll.Write,true,true);
  session.Playback("outMain");
  Check(linkedAll.All(0,"outMain")&&linkedAll.writes[0]==1,"linked default includes calls in a single write");
  Check(session.Restore()==""&&linkedAll.All(0,"out0"),"linked call device restored");
  for(int mode=0;mode<6;mode++){
   var f=new Fake();
   if(mode==0)f.failRead=2;
   if(mode==1)f.failBefore=2;
   if(mode==2)f.failAfter=2;
   if(mode==3)f.ignore=2;
   if(mode==4)f.blockReadAfter=2;
   var n=new NativeDefaults(false,f.Read,f.Write,true,true);
   n.Playback("outMain");
   if(mode==5)f.failRead=2;
   n.Verify();
   Check(f.ids[0,0]=="outMain"&&f.ids[0,1]=="outMain","call failure leaves media playing "+mode);
   Check(f.reads[1]+f.writes[1]==0&&f.writes[0]==(mode==0?2:3),"no mic access or call retry "+mode);
   f.failRead=f.failBefore=f.failAfter=f.ignore=f.blockReadAfter=-1;
   Check(n.Restore()==""&&f.Original(),"restore optional output after recovery "+mode);
  }
  var pending=new Fake();
  var partial=new NativeDefaults(false,pending.Read,pending.Write,true,true);
  Check(!partial.StartPlayback("outMain",()=>pending.writes[0]<2)&&pending.ids[0,2]=="out2",
    "cancel before changing the call output");
  Check(partial.Restore()==""&&pending.Original(),"cancelled call playback restores media");
  var media=new Fake{failRead=1};
  Fails(delegate{new NativeDefaults(false,media.Read,media.Write,true,true);},"media roles remain required");
 }
 static void Recovery(){
  var f=new Fake{failRead=5};
  Fails(delegate{f.Snapshot(true);},"missing mic at startup");
  Check(f.writes[0]+f.writes[1]==0,"snapshot failure changes nothing");
  f=new Fake();f.ids[0,0]=null;
  Fails(delegate{f.Snapshot(false);},"missing default");
  f=new Fake();var n=f.Snapshot(true);
  f.ids[0,0]="outManual";
  Fails(delegate{n.Playback("outX");},"changed between snapshot and start");
  Check(n.Restore()==""&&f.writes[0]==0,"newer default retained");
  f=new Fake();n=f.Snapshot(true);
  n.Playback("outX");n.Recording("micX");
  f.failBefore=5;f.failRead=1;f.ignore=3;
  Check(n.Restore()!="","restore reports unavailable roles");
  Check(f.ids[0,0]=="out0"&&f.ids[0,2]=="out2"&&f.ids[1,1]=="mic1","other roles still restored");
  f.failRead=f.failBefore=f.ignore=-1;
  Check(n.Restore()==""&&f.Original(),"safe retry");
  f=new Fake();n=f.Snapshot(true);
  n.Playback("outX");n.Recording("micX");
  f.ids[0,0]="outManual";f.ids[1,2]="micManual";
  Check(n.Restore()==""&&f.ids[0,0]=="outManual"&&f.ids[1,2]=="micManual","restore checks ownership without verifier");
  f=new Fake(true);n=f.Snapshot(false);n.Playback("outX");
  f.ids[0,0]="outManual";
  Check(n.Restore()!=""&&f.ids[0,0]=="outManual"&&f.ids[0,2]=="out2","do not overwrite through linked peer");
  f=new Fake();n=f.Snapshot(false);n.Playback("outX");
  f.failBefore=1;
  Fails(delegate{n.Playback("outY");},"partial change of existing route");
  f.failBefore=-1;
  Check(n.Restore()==""&&f.Original(),"both owned targets restored");
 }
 public static int Run(){
  passed=0;PlaybackOnly();Changes(false);Changes(true);Partial(false);Partial(true);LinkedCommunications();Automatic();AutomaticCalls();Recovery();
  return passed;
 }
}
