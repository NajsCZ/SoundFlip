// SPDX-License-Identifier: MIT
using System;

// A session borrows Windows' default endpoints. Save all approved roles before
// the first write. A subsequent change by the user always takes precedence.
internal sealed class NativeDefaults {
 const int Render=0,Capture=1;
 readonly int roles,optionalRole;
 readonly Func<int,int,string> get;
 readonly Action<string,int> set;
 readonly string[,] original,expected,pending;
 readonly bool[] active,linked,allLinked;
 bool closed,callsPaused;

 public NativeDefaults(bool includeMic,bool automated=false,bool includeCalls=false):this(includeMic,Audio.Default,Audio.SetRole,automated,includeCalls){}
 internal NativeDefaults(bool includeMic,Func<int,int,string> read,Action<string,int> write,bool automated=false,bool includeCalls=false){
  if(automated&&includeMic)throw new InvalidOperationException("Automatic listening cannot switch microphones.");
  // Auto Share borrows the communications output only when requested.
  // Manual sessions keep their existing three-role contract.
  roles=automated&&!includeCalls?2:3;
  optionalRole=automated&&includeCalls?2:-1;
  get=read;set=write;
  int flows=includeMic?2:1;
  original=new string[flows,roles];expected=new string[flows,roles];pending=new string[flows,roles];
  active=new bool[flows];linked=new bool[flows];allLinked=new bool[flows];
  for(int flow=0;flow<flows;flow++)for(int role=0;role<roles;role++)
   original[flow,role]=expected[flow,role]=ReadForSession(flow,role);
 }

 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string Device(int flow){return flow==Render?"playback device":"microphone";}
 string Read(int flow,int role){
  try{
   string id=get(role,flow);
   if(!String.IsNullOrWhiteSpace(id))return id;
  }catch(Exception e){throw new InvalidOperationException("Cannot read the default "+Device(flow)+". Check Windows Sound settings.",e);}
  throw new InvalidOperationException("Select a default "+Device(flow)+" in Windows Sound settings.");
 }
 // Optional call playback must never interrupt mirroring. Keep ownership
 // information for Restore if a read failed after Windows accepted a write.
 bool Paused(int role){return role==optionalRole&&callsPaused;}
 string ReadForSession(int flow,int role){
  if(Paused(role))return null;
  try{return Read(flow,role);}
  catch(InvalidOperationException){
   if(role!=optionalRole)throw;
   callsPaused=true;return null;
  }
 }
 void Forget(int flow,int role){
  expected[flow,role]=original[flow,role];pending[flow,role]=null;
 }
 void CheckFlow(int flow){
  for(int role=0;role<roles;role++){
   string now=ReadForSession(flow,role);
   if(now==null||Same(now,expected[flow,role]))continue;
   Forget(flow,role);
   if(role==optionalRole){callsPaused=true;continue;}
   throw new InvalidOperationException("Windows changed the default "+Device(flow)+". Check your devices and start sharing again.");
  }
 }
 public void Verify(){
  for(int flow=0;flow<active.Length;flow++)if(active[flow])CheckFlow(flow);
 }

 public void Playback(string id){Apply(Render,id);}
 internal bool StartPlayback(string id,Func<bool> stillWanted){return Apply(Render,id,stillWanted);}
 public void Recording(string id){
  if(active.Length<=Capture)throw new InvalidOperationException("Microphone switching was not enabled for this session.");
  Apply(Capture,id);
 }
 bool Apply(int flow,string id,Func<bool> stillWanted=null){
  if(closed)throw new InvalidOperationException("This sharing session has ended.");
  if(String.IsNullOrWhiteSpace(id))throw new InvalidOperationException("Select a "+Device(flow)+" first.");
  CheckFlow(flow);
  active[flow]=true;
  for(int role=0;role<roles;role++){
   if(Paused(role)||Same(expected[flow,role],id))continue;
   // A slow Windows endpoint query may outlive the poll that authorized
   // automatic sharing. Do not write another role after cancellation.
   if(stillWanted!=null&&!stillWanted())return false;
   // Console and multimedia can move together. Remember both candidate
   // changes before calling Windows, even if a setter fails after writing.
   for(int r=0;r<roles;r++)if(!Paused(r)&&!Same(expected[flow,r],id))pending[flow,r]=id;
   Exception failure=null;
   try{set(id,role);}catch(Exception e){failure=e;}
   for(int r=0;r<roles;r++){
    if(pending[flow,r]==null)continue;
    string now=ReadForSession(flow,r);
    if(now==null)continue;
    if(Same(now,id)){
     expected[flow,r]=id;
     if(r!=role){
      if(r<2&&role<2)linked[flow]=true;
      else allLinked[flow]=true;
     }
    }
    pending[flow,r]=null;
   }
   if(failure!=null||!Same(expected[flow,role],id)){
    if(role==optionalRole){callsPaused=true;continue;}
    throw new InvalidOperationException("Windows could not switch the default "+Device(flow)+". Reconnect it and try again.",failure);
   }
   CheckFlow(flow);
  }
  return true;
 }

 bool Ours(int flow,int role,string now){
  return !Same(now,original[flow,role])&&(Same(now,expected[flow,role])||Same(now,pending[flow,role]));
 }
 bool RestoreRole(int flow,int role){
  string before=original[flow,role];
  if(Same(before,expected[flow,role])&&pending[flow,role]==null)return true;
  string now=Read(flow,role);
  if(!Ours(flow,role,now)){Forget(flow,role);return true;}
  if(allLinked[flow]){
   // Some devices also move the communications role along with playback.
   // Preserve later manual choices even on systems that link all roles.
   for(int peer=0;peer<roles;peer++)if(peer!=role){
    string other=Read(flow,peer);
    if(!Same(other,before)&&(!Ours(flow,peer,other)||!Same(before,original[flow,peer])))return false;
   }
  }else if(role<2&&linked[flow]){
   // Do not overwrite another selection through a linked role. If the
   // two original defaults cannot both be restored, report it explicitly.
   int peer=1-role;
   string other=Read(flow,peer);
   if(!Same(other,before)&&(!Ours(flow,peer,other)||!Same(before,original[flow,peer])))return false;
  }
  // A USB disconnect or a manual change can occur while checking peers.
  // Reduce the read/write race by checking ownership at the point of use.
  if(!Ours(flow,role,Read(flow,role))){Forget(flow,role);return true;}
  set(before,role);
  if(!Same(Read(flow,role),before))return false;
  Forget(flow,role);
  return true;
 }
 public string Restore(){
  closed=true;
  bool ok=true;
  // Release capture first. A disconnected device must never prevent attempts
  // to put the other defaults back. Failed roles can be retried safely.
  for(int flow=active.Length-1;flow>=0;flow--){
   active[flow]=false;
   for(int role=0;role<roles;role++){
    try{if(!RestoreRole(flow,role))ok=false;}catch(Exception){ok=false;}
   }
  }
  return ok?"":"Some previous audio defaults could not be restored. Check Windows Sound settings.";
 }
}
