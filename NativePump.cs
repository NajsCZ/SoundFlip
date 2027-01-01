// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;

// All the I/O below runs on the same thread. The UI publishes immutable
// snapshots. A disabled mic is physically closed, not merely attenuated.
sealed class NativePump : IDisposable {
 readonly NativeMix mix=new NativeMix();
 readonly VoiceGate[] gates={new VoiceGate(),new VoiceGate()};
 readonly SpeechWindow[] speech={new SpeechWindow(),new SpeechWindow()};
 readonly long[] lastPacket=new long[2];
 readonly bool[] waiting=new bool[2];
 public readonly int[] PacketGaps=new int[2],LongestPacketGap=new int[2];
 public int GapMask {get{return (waiting[0]?1:0)|(waiting[1]?2:0);}}
 public int DuckRequest {get;private set;}
 readonly IAudioPipe[] inputs=new IAudioPipe[3],outputs=new IAudioPipe[3];
 readonly float[] block=new float[32768],peaks=new float[4];
 readonly Func<string,IAudioPipe> openMic;
 readonly SharedDevices devices;
 readonly string[] micIssue={"",""};
 readonly long[] retryAt=new long[2];
 ReturnFilter returnFilter;
 SharedLevels last;
 bool mirrorMain;
 long meterTime;
 long lastGuestWrite;
 public int WriteGaps {get;private set;}
 public int LongestGap {get;private set;}
 public NativePump(SharedDevices d,Func<string,IAudioPipe> mic){devices=d;openMic=mic;DuckRequest=-1;}
 public void Attach(int slot,IAudioPipe stream){outputs[slot]=stream;}
 // Attach the playback capture before applying the first routing snapshot.
 public void Guest(IAudioPipe stream,bool mirror=false){
  inputs[2]=stream;mirrorMain=mirror;
 }
 // 0/1 = raw mic levels, 2 = captured stereo, 3 = submitted guest audio.
 public float Peak(int i){return peaks[i];}
 public string MicIssue(int slot){return micIssue[slot];}
 public int OpenMask {get{return (inputs[0]==null?0:1)|(inputs[1]==null?0:2);}}
 public int[] MicErrors=new int[2],MicGaps=new int[2],LastCode=new int[2];
 void Measure(int slot,int frames){
  float v=peaks[slot];
  for(int n=0;n<frames*2;n++){
   float sample=Math.Abs(block[n]);
   if(sample>v&&!float.IsInfinity(sample))v=Math.Min(1,sample);
  }
  peaks[slot]=v;
 }
 static void Close(ref IAudioPipe pipe){
  var old=pipe;pipe=null;
  if(old!=null)old.Dispose();
 }
 void FlushMic(int i){
  speech[i].Reset();lastPacket[i]=0;waiting[i]=false;
  gates[i].Reset();peaks[i]=0;mix.ResetSource(i);
 }
 void MicFailed(int i,Exception e,long now){
  MicErrors[i]++;LastCode[i]=e.GetBaseException().HResult;
  // An unplugged mic must not tear down Windows playback, the partner's
  // mic, or the user's separate voice bridge. Retry this exact input only.
  FlushMic(i);
  try{Close(ref inputs[i]);}catch(Exception){}
  micIssue[i]=String.IsNullOrWhiteSpace(e.Message)?"Microphone unavailable.":e.Message;
  retryAt[i]=now+2L*Stopwatch.Frequency;
 }
 void OpenMic(int i,long now){
  try{
   string id=devices.Mics[i];
   if(String.IsNullOrWhiteSpace(id))throw new InvalidOperationException("Choose a microphone.");
   inputs[i]=openMic(id);
   if(inputs[i]==null)throw new InvalidOperationException("Microphone unavailable.");
   retryAt[i]=0;micIssue[i]="";
  }catch(OperationCanceledException){throw;}
   catch(Exception e){MicFailed(i,e,now);}
 }
 void Mic(int i,bool on){
  if(on){
   if(inputs[i]==null&&retryAt[i]==0)OpenMic(i,Stopwatch.GetTimestamp());
   return;
  }
  retryAt[i]=0;micIssue[i]="";
  if(inputs[i]==null)return;
  FlushMic(i);
  try{Close(ref inputs[i]);}catch(Exception e){micIssue[i]=e.Message;}
 }
 public void Apply(SharedLevels s){
  if(s==last)return;
  if(s.Duck==0||!s.First||!s.Second){
   speech[0].Reset();speech[1].Reset();DuckRequest=-1;
  }
  bool send=s.Send&&outputs[2]!=null;
  // Windows endpoint loopback includes the guest speech played on MAIN.
  // Track only actual writes to MAIN to remove that return from the copy.
  if(mirrorMain&&outputs[0]!=null&&returnFilter==null)returnFilter=new ReturnFilter();
  int monitor=outputs[0]==null?0:s.Vol1;
  // Do not open a mic for which nobody is listening or receiving.
  // An uncertain radio reading cannot open a new stream or retry a lost one.
  Mic(0,(!s.ContinueOnly||inputs[0]!=null)&&s.Mic1&&(send||(s.Talk&&s.Second&&s.Vol2>0&&outputs[1]!=null)));
  Mic(1,(!s.ContinueOnly||inputs[1]!=null)&&s.Mic2&&(send||(s.Talk&&s.First&&monitor>0)));
  if(!s.Second||s.Vol2==0)peaks[3]=0;
  if(last!=null){
   for(int i=0;i<2;i++){
    bool changed=i==0?last.Auto1!=s.Auto1:last.Auto2!=s.Auto2;
    bool listener=i==0?s.Second&&s.Vol2>0&&(!last.Second||last.Vol2==0):s.First&&monitor>0&&(!last.First||last.Vol1==0);
    if(changed||(send&&!last.Send)||(s.Talk&&(!last.Talk||listener))){
     if(inputs[i]!=null){
      try{inputs[i].Discard();}
      catch(OperationCanceledException){throw;}
      catch(Exception e){MicFailed(i,e,Stopwatch.GetTimestamp());}
     }
     gates[i].Reset();if(changed)mix.ResetSource(i);
    }
   }
   if(inputs[2]!=null&&s.Second&&!last.Second){
    inputs[2].Discard();
    if(returnFilter!=null)returnFilter.Gap();
   }
  }
  mix.Configure(s.First,s.Second,s.Mic1,s.Mic2,s.Talk,send,inputs[2]!=null,
                monitor,s.Vol2,s.Gain1,s.Gain2);
  last=s;
 }
 public void Step(){Step(Stopwatch.GetTimestamp());}
 internal void Step(long now){
  // A silent loopback may stop producing packets. Use elapsed time for
  // the 180 ms meter release even while no endpoint has new samples.
  if(now>meterTime){
   float release=(float)Math.Exp(-(now-meterTime)/(0.180*Stopwatch.Frequency));
   for(int i=0;i<peaks.Length;i++){
    peaks[i]*=release;
    if(peaks[i]<0.00001f)peaks[i]=0;
   }
  }
  meterTime=now;
  for(int i=0;i<3;i++){
   if(i<2&&retryAt[i]!=0&&now>=retryAt[i]&&last!=null&&!last.ContinueOnly)OpenMic(i,now);
   var source=inputs[i];
   if(source==null)continue;
   int n;bool gap;
   try{n=source.Read(block);gap=source.Discontinuity;}
   catch(OperationCanceledException){throw;}
   catch(Exception e){
    if(i==2)throw;
    MicFailed(i,e,now);continue;
   }
   if(gap){
    mix.ResetSource(i);
    if(i<2){
     gates[i].Reset();speech[i].Reset();
     // Drivers can mark the very first packet as discontinuous.
     if(lastPacket[i]!=0)MicGaps[i]++;
    }
    else if(returnFilter!=null)returnFilter.Gap();
   }
   if(i<2){
    long prev=lastPacket[i];
    if(prev!=0&&now>prev){
     long elapsed=now-prev;
     if(elapsed>=Stopwatch.Frequency*80L/1000){
      if(!waiting[i]){PacketGaps[i]++;waiting[i]=true;}
      LongestPacketGap[i]=Math.Max(LongestPacketGap[i],(int)Math.Min(int.MaxValue,elapsed*1000.0/Stopwatch.Frequency));
     }
    }
    if(n>0){lastPacket[i]=now;waiting[i]=false;}
   }
   if(n==0)continue;
   if(i<2){
    if(last.Duck>0&&last.First&&last.Second)speech[i].Feed(block,n,now);
    float peak=gates[i].Process(block,n,i==0?last.Auto1:last.Auto2);
    peaks[i]=Math.Max(peak,peaks[i]);
   }else{
    Measure(2,n);
    // Keep cancelling in-flight guest audio after mute. Never put the
    // reference into a mix queue or the optional voice bridge.
    if(returnFilter!=null)returnFilter.Filter(block,n);
   }
   mix.Push(i,block,n);
  }
  // Only live microphone packets can trigger the reduction. MAIN is played
  // directly by Windows. Its mirror already contains the reduced app mix.
  DuckRequest=last==null||last.Duck==0||!last.First||!last.Second||OpenMask==0?-1:
   speech[0].Active(now)||speech[1].Active(now)?last.Duck:0;
  for(int i=0;i<3;i++){
   var dest=outputs[i];
   if(dest==null)continue;
   int queued=dest.BufferFrames-dest.Writable();
   int frames=Math.Min(960,dest.BufferFrames)-queued;
   if(frames<=0)continue;
   mix.Pull(i,block,frames);
   dest.Write(block,frames);
   if(i==0&&returnFilter!=null)returnFilter.Rendered(block,frames);
   if(i==1){
    Measure(3,frames);
    if(lastGuestWrite>0&&now>lastGuestWrite){
     long elapsed=now-lastGuestWrite;
     if(elapsed>=Stopwatch.Frequency*60L/1000){
      WriteGaps++;
      LongestGap=Math.Max(LongestGap,(int)Math.Min(int.MaxValue,elapsed*1000.0/Stopwatch.Frequency));
     }
    }
    lastGuestWrite=now;
   }
  }
 }
 public void Dispose(){
  Exception issue=null;
  for(int i=0;i<3;i++){
   try{Close(ref inputs[i]);}catch(Exception e){issue=e;}
   try{Close(ref outputs[i]);}catch(Exception e){issue=e;}
  }
  gates[0].Reset();gates[1].Reset();mix.Clear();Array.Clear(block,0,block.Length);
  if(returnFilter!=null)returnFilter.Clear();
  Array.Clear(peaks,0,peaks.Length);
  if(issue!=null)throw issue;
 }
}
