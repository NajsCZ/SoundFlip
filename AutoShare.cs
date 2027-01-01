// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Text;

enum AutoAction { None, Start, Stop }

// One explicit listening opt-in for one ordered pair. The owner checks Matches
// against the current profile before polling. No mic or process permissions.
sealed class AutoShare {
 const string Header="SoundFlip AutoShare 1";
 const int InitialDelay=8000,MaxDelay=60000;
 public string First {get;private set;}
 public string Second {get;private set;}
 public bool Enabled {get;private set;}
 bool startPending,stopPending,checking;
 int retryDelay;
 long failedAt;

 public AutoShare(){Disable();}
 static bool ValidId(string id){
  if(String.IsNullOrWhiteSpace(id)||id.Length>1024||id!=id.Trim())return false;
  foreach(char c in id)if(Char.IsControl(c)||c=='\uFFFD')return false;
  return true;
 }
 public void Enable(string first,string second){
  Disable();
  if(!ValidId(first)||!ValidId(second)||Config.Same(first,second))return;
  First=first;Second=second;Enabled=true;
 }
 public void Disable(){
  Enabled=false;First=Second="";Reset();
 }
 public bool Matches(SharedSettings s){
  return Enabled&&s!=null&&s.Phones!=null&&s.Phones.Length==2&&
         Config.Same(First,s.Phones[0])&&Config.Same(Second,s.Phones[1]);
 }
 public static AutoShare Load(string path){
  var rule=new AutoShare();
  try{
   if(!File.Exists(path)||new FileInfo(path).Length>8192)return rule;
   string[] lines=File.ReadAllLines(path,new UTF8Encoding(false,true));
   if(lines.Length==4&&lines[0]==Header&&lines[1]=="1")rule.Enable(lines[2],lines[3]);
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
   catch(NotSupportedException){}catch(System.Security.SecurityException){}
  return rule;
 }
 public void Save(string path){
  string temp=path+"."+Guid.NewGuid().ToString("N")+".new";
  try{
   File.WriteAllLines(temp,new[]{Header,Enabled?"1":"0",First,Second},new UTF8Encoding(false,true));
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }

 // Clear transient state without altering the opt-in or the selected pair.
 public void Reset(){
  retryDelay=0;failedAt=0;
  startPending=stopPending=checking=false;
 }
 public void Failed(long nowMs){
  if(!Enabled)return;
  startPending=stopPending=checking=false;
  failedAt=nowMs;
  retryDelay=retryDelay==0?InitialDelay:Math.Min(MaxDelay,retryDelay*2);
 }
 static bool PendingOrOn(string value){return value=="Checking"||value=="On";}

 // Exactly one call per completed Router scan. During a transient Checking
 // scan the caller still supplies muted levels for the uncertain headset.
 public AutoAction Poll(string firstState,string secondState,bool runningOrStarting,bool stopping,long nowMs,bool holdingG935=false){
  if(!Enabled)return AutoAction.None;
  // A confirmed power cycle allows a fresh attempt. A flaky sensor reading
  // or a missing Windows endpoint alone must not defeat the retry delay.
  if(firstState=="Off"||secondState=="Off")retryDelay=0;
  if(stopping){
   startPending=checking=false;stopPending=true;
   return AutoAction.None;
  }
  if(runningOrStarting)startPending=false;
  else stopPending=false;
  if(stopPending)return AutoAction.None;
  bool active=runningOrStarting||startPending;
  if(firstState=="On"&&secondState=="On"){
   checking=false;
   if(active)return AutoAction.None;
   if(retryDelay!=0&&(nowMs<failedAt||nowMs-failedAt<retryDelay))return AutoAction.None;
   startPending=true;
   return AutoAction.Start;
  }
  if(!active)return AutoAction.None;
  if((!checking||(runningOrStarting&&holdingG935))&&PendingOrOn(firstState)&&PendingOrOn(secondState)){
   checking=true;
   return AutoAction.None;
  }
  checking=startPending=false;stopPending=true;
  return AutoAction.Stop;
 }
}
