// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

// One handle for one Windows render session instance. It is never identified
// by an application name or by PID alone. All handles belong to the MTA below.
interface IAppGain:IDisposable {
 string Id {get;}
 float Read();
 void Write(float value);
 bool Active {get;}
}

sealed class DuckBank:IDisposable {
 sealed class Entry {
  public IAppGain Handle;
  public float Original,Last;
  public bool Touched,Manual;
  public void Set(float factor){
   if(Manual)return;
   float current=Handle.Read();
   if(!(current>=0&&current<=1))throw new InvalidOperationException("Invalid volume.");
   // Always honor a new position in the user's mixer, including a manual
   // change made just before we would have restored the previous level.
   if(Math.Abs(current-Last)>0.0001f){Manual=true;return;}
   float value=Original*factor;
   if(value==current)return;
   Handle.Write(value);
   Last=value;Touched=value!=Original;
  }
 }
 readonly Dictionary<string,Entry> items=new Dictionary<string,Entry>(StringComparer.Ordinal);
 readonly Func<List<IAppGain>> discover;
 readonly Action<int> error;
 long rescan;
 int target;
 long since;
 float start,depth;
 public int Count {get{return items.Count;}}
 public DuckBank(Func<List<IAppGain>> enumerate,Action<int> onError){discover=enumerate;error=onError;}
 void Fail(Exception ex){error(ex.GetBaseException().HResult);}
 void Release(IAppGain handle){try{handle.Dispose();}catch(Exception e){Fail(e);}}
 void Scan(){
  List<IAppGain> list;
  try{list=discover();}catch(Exception e){Fail(e);return;}
  foreach(var h in list){
   bool keep=false;
   try{
    if(String.IsNullOrEmpty(h.Id)||items.ContainsKey(h.Id))continue;
    float original=h.Read();
    if(!(original>0&&original<=1))continue;
    items.Add(h.Id,new Entry{Handle=h,Original=original,Last=original});
    keep=true;
   }catch(Exception e){Fail(e);}
   finally{if(!keep)Release(h);}
  }
 }
 void Restore(Entry e){
  if(!e.Touched||e.Manual)return;
  for(int k=0;k<3;k++){
   try{e.Set(1);return;}catch(Exception ex){if(k==2)Fail(ex);}
  }
 }
 // Call from one control thread. All changes are absolute fractions of
 // the saved baseline, never compounded with feedback from previous ticks.
 internal void Tick(long ms,int request){
  if(request<0){Clear();return;}
  request=Math.Min(100,request);
  if(target!=request){start=depth;since=ms;target=request;}
  float duration=target>start?80:320;
  float t=Math.Max(0,Math.Min(1,(ms-since)/duration));
  depth=t>=1?target:start+(target-start)*t;
  if(depth<=0&&target==0){Clear();return;}
  bool scan=target>0&&ms>=rescan;
  if(scan){rescan=ms+600;Scan();}
  if(t==1&&depth==start&&!scan)return;
  if(t==1)start=target;
  foreach(Entry e in items.Values){
   if(e.Manual)continue;
   try{
    if(scan&&!e.Handle.Active){Restore(e);e.Manual=true;continue;}
    e.Set(1-depth/100f);
   }catch(Exception ex){Fail(ex);Restore(e);e.Manual=true;}
  }
 }
 public void Clear(){
  if(target==0&&depth==0&&items.Count==0){start=0;rescan=0;return;}
  foreach(Entry e in items.Values){Restore(e);Release(e.Handle);}
  items.Clear();start=depth=target=0;rescan=0;
 }
 public void Dispose(){Clear();}
}

// A slow Windows mixer or an expired audio session cannot block audio packets.
// A lost heartbeat restores the mixer even if the WASAPI worker stalls.
sealed class DuckWorker:IDisposable {
 readonly string endpoint;
 readonly Func<List<IAppGain>> open;
 readonly Thread worker;
 volatile int request=-1;
 long heartbeat;
 volatile bool closing;
 public volatile int Failure,Count;
 public DuckWorker(string id):this(id,null){}
 internal DuckWorker(string id,Func<List<IAppGain>> open){
  endpoint=id;this.open=open;
  worker=new Thread(Run){Name="SoundFlip app volumes"};
  worker.SetApartmentState(ApartmentState.MTA);
  worker.Start();
 }
 public void Send(int percent){
  Interlocked.Exchange(ref heartbeat,Stopwatch.GetTimestamp());
  request=percent;
 }
 void Run(){
  try{
   var clock=Stopwatch.StartNew();
   using(var bank=new DuckBank(open??(()=>ProcessAudio.AppVolumes(endpoint)),code=>Failure=code)){
    while(!closing){
     int value=request;
     if(Stopwatch.GetTimestamp()-Interlocked.Read(ref heartbeat)>Stopwatch.Frequency/2)value=-1;
     bank.Tick(clock.ElapsedMilliseconds,value);Count=bank.Count;
     Thread.Sleep(20);
    }
   }
  }catch(Exception ex){Failure=ex.GetBaseException().HResult;}
  finally{Count=0;}
 }
 public void Dispose(){closing=true;worker.Join();}
}
