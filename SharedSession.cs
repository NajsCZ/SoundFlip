// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

// Windows audio clients never cross threads. No calls to the UI are made here.
sealed class SharedSession {
 [DllImport("winmm.dll")][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern uint timeBeginPeriod(uint value);
 [DllImport("winmm.dll")][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern uint timeEndPeriod(uint value);
 readonly SharedDevices devices;
 readonly bool automated,localMics,includeCalls;
 readonly Thread worker;
 readonly object guard=new object();
 volatile bool stop,handoff;
 volatile int gate;
 bool confirmed,invalidVoice;
 SharedLevels levels;
 SharedLevels localHold;
 long voiceUntil;
 int keepMask;
 public volatile int OpenMics,MainErrors,GuestErrors,MainGaps,GuestMicGaps,MainCode,GuestCode;
 public volatile int FailureCode;
 public volatile int DuckCode,DuckCount,GapMask,MainPacketGaps,GuestPacketGaps,MainPacketMax,GuestPacketMax;
 public volatile bool DuckFailed;
 DuckWorker duck;
 int prevMainPackets,prevGuestPackets;
 public int ContinuingMics {get{lock(guard)return Holding&&localHold!=null&&!stop?keepMask&OpenMics:0;}}
 int prevMainErrors,prevGuestErrors,prevMainGaps,prevGuestGaps;
 long beat,holdUntil;
 bool lastPair,lastGuest;
 public volatile bool Holding;
 public volatile bool Running,Done,HasSpeakers;
 public volatile float Meter1,Meter2,SourceMeter,GuestMeter;
 public volatile int GuestGaps,LongestGap;
 int lastGaps;
 public volatile bool Mirroring;
 public volatile string CaptureNote="",FirstIssue="",SecondIssue="";
 public volatile string Error="",Notice="Checking Windows devices…";
 public SharedSession(SharedDevices pair):this(pair,false){}
 public SharedSession(SharedDevices pair,bool automated):this(pair,automated,false){}
 // This capability applies to the immutable pair selected at session start.
 public SharedSession(SharedDevices pair,bool automated,bool localMics,bool includeCalls=false){
  this.localMics=automated&&localMics;
  this.includeCalls=automated&&includeCalls;
  devices=pair;this.automated=automated;
  worker=new Thread(Run){Name="SoundFlip Shared mode"};
  worker.SetApartmentState(ApartmentState.MTA);
 }
 public void Start(){worker.Start();}
 public void Update(SharedLevels mix,bool poll){UpdateAt(mix,poll,Stopwatch.GetTimestamp());}
 internal void UpdateAt(SharedLevels mix,bool poll,long now){
  lock(guard){
   bool pair=mix!=null&&mix.First&&mix.Second;
   // Start the playback grace period once, on a fresh reading following
   // confirmed playback. A new reading or repaint cannot renew it.
   bool hold=false;
   if(mix!=null&&mix.PlaybackOnly!=null&&Running&&!stop){
    if(Holding)hold=now<holdUntil&&(!poll||mix.ExtendedCheck);
    else if(poll&&beat!=0&&now>=beat&&now-beat<Stopwatch.Frequency*4&&
       (lastPair||(!automated&&lastGuest&&mix.ExtendedCheck))){
     hold=true;
     holdUntil=now+Stopwatch.Frequency*(mix.ExtendedCheck?6500L:1600L)/1000L;
     // Keep approved, already-open local mics for up to five seconds
     // from the first negative G935 reply. A confirmed power-off ends
     // the hold immediately. Unanswered checks retain the shorter cap.
     voiceUntil=Math.Min(holdUntil,now+5L*Stopwatch.Frequency);
     keepMask=automated&&localMics&&confirmed&&lastPair&&!invalidVoice&&
       devices.Voice==null&&!devices.UseWindowsMic?OpenMics:0;
    }
   }
   if(!hold||now>=voiceUntil)keepMask=0;
   else keepMask&=mix.EligibleMics&OpenMics;
   localHold=keepMask!=0?mix.ContinueLocal(keepMask):null;
   if(poll){
    lastPair=pair;lastGuest=mix!=null&&mix.Second&&mix.PlaybackOnly==null;
   }
   Holding=hold;
   if(automated){
    if(mix!=null&&(mix.Send||(!localMics&&(mix.Mic1||mix.Mic2))))invalidVoice=true;
    if(invalidVoice||(!pair&&!hold)){
     // Invalidate even a short gap between worker iterations. The next
     // confirmed pair gets fresh endpoint buffers and a fresh mixer.
     confirmed=false;gate++;
    }else if(poll&&pair)confirmed=true;
   }
   levels=mix;
   if(poll)beat=now;
  }
 }
 public void Stop(){stop=true;}
 // Standard switching takes over only after Done. Replaying a pre-session
 // default here could briefly select speakers or a now powered-off headset.
 public void StopForHandoff(){
  if(automated)handoff=true;
  Stop();
 }
 public void Join(){Stop();worker.Join();}
 void Cancel(){if(stop)throw new OperationCanceledException();}
 SharedLevels Current(){return CurrentAt(Stopwatch.GetTimestamp());}
 internal SharedLevels CurrentAt(long now){
  if(beat==0)return null;
  if(Holding){
   if(stop||now>=voiceUntil){keepMask=0;localHold=null;}
   if(now<holdUntil)return localHold??levels.PlaybackOnly;
   Holding=false;
   if(automated){confirmed=false;gate++;}
  }
  if(now-beat>Stopwatch.Frequency*8L)
   throw new InvalidOperationException("Headset detection stopped responding. Check both receivers.");
  return levels;
 }
 SharedLevels Snapshot(){lock(guard)return Current();}
 SharedLevels AutomaticLevels(out int revision){
  lock(guard){
   revision=gate;
   if(invalidVoice)throw new InvalidOperationException("Automatic sharing cannot use an unapproved mic or a chat device.");
   var s=Current();
   return confirmed?s:null;
  }
 }
 void Validate(){
  if(automated){
   if(devices.GuestPid!=SharedSettings.MirrorMain||devices.Voice!=null||devices.UseWindowsMic)
    throw new InvalidOperationException("Automatic listening requires main headset mirroring without voice chat.");
   if(Config.Same(devices.Phones[0],devices.Phones[1])||
      Config.Same(devices.Phones[0],devices.Speakers)||Config.Same(devices.Phones[1],devices.Speakers))
    throw new InvalidOperationException("Choose two separate physical headsets.");
   if(localMics&&(String.IsNullOrEmpty(devices.Mics[0])||String.IsNullOrEmpty(devices.Mics[1])||
      Config.Same(devices.Mics[0],devices.Mics[1])))
    throw new InvalidOperationException("Choose two different microphones on Home.");
   var phones=Audio.Scan();
   for(int i=0;i<2;i++)SharedDevices.Physical(phones,devices.Phones[i],"Headset "+(i+1));
   return;
  }
  var outputs=Audio.Scan();var inputs=Audio.Scan(1);
  HasSpeakers=outputs.ContainsKey(devices.Speakers);
  if(HasSpeakers)SharedDevices.Physical(outputs,devices.Speakers,"Speakers");
  for(int i=0;i<2;i++){
   SharedDevices.Physical(outputs,devices.Phones[i],"Headset "+(i+1));
   if(devices.Mics[i]!=""&&inputs.ContainsKey(devices.Mics[i]))
    SharedDevices.Physical(inputs,devices.Mics[i],"Microphone "+(i+1));
  }
  var voice=devices.Voice;
  if(voice==null)return;
  string label,source;
  if(!inputs.TryGetValue(voice.Input,out label)||!outputs.TryGetValue(voice.Output,out source)||
     source!=voice.Source||label!=voice.Label)
   throw new InvalidOperationException("Voice chat devices changed. Choose the pair again or use Local only.");
  ProcessAudio.EnsureDedicated(voice.Output);
  Notice="Testing the voice chat connection…";
  BridgeProbe.Check(voice,()=>stop);
 }
 static InvalidOperationException AppGone(){
  return new InvalidOperationException("The selected app closed or restarted. Choose it again under Guest audio.");
 }
 // Stop or a power change may arrive inside an in-progress capture read.
 // Check the original gate again immediately before submitting guest audio.
 sealed class LocalOutput:IAudioPipe {
  readonly SharedSession owner;
  readonly int revision;
  readonly IAudioPipe output;
  public LocalOutput(SharedSession owner,int revision,int slot){
   this.owner=owner;this.revision=revision;
   output=Wasapi.Output(owner.devices.Phones[slot]);
  }
  public int BufferFrames{get{return output.BufferFrames;}}
  public bool Discontinuity{get{return false;}}
  public int Writable(){return output.Writable();}
  public void Write(float[] stereo,int frames){
   if(!owner.stop&&revision==owner.gate)output.Write(stereo,frames);
  }
  public int Read(float[] stereo){throw new NotSupportedException();}
  public void Discard(){throw new NotSupportedException();}
  public void Dispose(){output.Dispose();}
 }
 IAudioPipe LocalMic(string id){
  if(!localMics||(!Config.Same(id,devices.Mics[0])&&!Config.Same(id,devices.Mics[1])))
   throw new InvalidOperationException("This microphone was not selected for local talk.");
  Cancel();
  SharedDevices.Physical(Audio.Scan(1),id,"Microphone");
  return Wasapi.Microphone(id);
 }
 void Meters(NativePump pump){
  if(duck==null&&!DuckFailed&&pump.DuckRequest>=0){
   try{duck=new DuckWorker(devices.Phones[0]);}
   catch(Exception e){DuckCode=e.GetBaseException().HResult;DuckFailed=true;}
  }
  if(duck!=null){
   duck.Send(pump.DuckRequest);
   DuckCount=Math.Max(DuckCount,duck.Count);
   if(duck.Failure!=0){DuckCode=duck.Failure;DuckFailed=true;}
  }
  GapMask=pump.GapMask;
  MainPacketGaps+=pump.PacketGaps[0]-prevMainPackets;prevMainPackets=pump.PacketGaps[0];
  GuestPacketGaps+=pump.PacketGaps[1]-prevGuestPackets;prevGuestPackets=pump.PacketGaps[1];
  MainPacketMax=Math.Max(MainPacketMax,pump.LongestPacketGap[0]);
  GuestPacketMax=Math.Max(GuestPacketMax,pump.LongestPacketGap[1]);
  OpenMics=pump.OpenMask;
  MainCode=pump.LastCode[0];GuestCode=pump.LastCode[1];
  MainErrors+=pump.MicErrors[0]-prevMainErrors;prevMainErrors=pump.MicErrors[0];
  GuestErrors+=pump.MicErrors[1]-prevGuestErrors;prevGuestErrors=pump.MicErrors[1];
  MainGaps+=pump.MicGaps[0]-prevMainGaps;prevMainGaps=pump.MicGaps[0];
  GuestMicGaps+=pump.MicGaps[1]-prevGuestGaps;prevGuestGaps=pump.MicGaps[1];
  if(pump.WriteGaps>lastGaps){
   LongestGap=Math.Max(LongestGap,pump.LongestGap);
   GuestGaps+=pump.WriteGaps-lastGaps;lastGaps=pump.WriteGaps;
  }
  Meter1=pump.Peak(0);Meter2=pump.Peak(1);
  SourceMeter=pump.Peak(2);GuestMeter=pump.Peak(3);
  FirstIssue=pump.MicIssue(0);SecondIssue=pump.MicIssue(1);
 }
 void Listen(NativeDefaults defaults){
  Notice="Waiting for both headsets…";
  var waiting=Stopwatch.StartNew();
  bool selected=false;
  while(!stop){
   int revision;
   if(AutomaticLevels(out revision)==null){
    if(!selected&&waiting.ElapsedMilliseconds>12000)
     throw new InvalidOperationException("Waiting for both headsets to turn on.");
    Thread.Sleep(10);continue;
   }
   Cancel();
   if(!selected){
    selected=defaults.StartPlayback(devices.Phones[0],()=>!stop&&gate==revision);
    if(!selected)continue;
   }
   if(stop||gate!=revision)continue;
   Notice="Mirroring the main headset…";
   using(var pump=new NativePump(devices,LocalMic)){
    lastGaps=prevMainErrors=prevGuestErrors=prevMainGaps=prevGuestGaps=OpenMics=0;
    prevMainPackets=prevGuestPackets=0;
    pump.Attach(1,new LocalOutput(this,revision,1));
    if(stop||gate!=revision)continue;
    if(localMics)pump.Attach(0,new LocalOutput(this,revision,0));
    if(stop||gate!=revision)continue;
    pump.Guest(Wasapi.Mirror(devices.Phones[0]),true);
    if(stop||gate!=revision)continue;
    defaults.Verify();
    Mirroring=true;
    var check=Stopwatch.StartNew();
    while(!stop&&revision==gate){
     if(check.ElapsedMilliseconds>=1000){defaults.Verify();check.Restart();}
     int current;var s=AutomaticLevels(out current);
     if(stop||current!=revision||s==null)break;
     pump.Apply(s);pump.Step();
     Meters(pump);
     Running=true;Thread.Sleep(3);
    }
   }
   if(duck!=null)duck.Send(-1);
   Running=false;OpenMics=0;Meter1=Meter2=SourceMeter=GuestMeter=0;Notice="Waiting for both headsets…";
  }
 }
 void Stream(NativeDefaults defaults,NativePump pump,Process app){
  Cancel();
  Notice="Waiting for headset power readings…";
  var started=Stopwatch.StartNew();
  while(Snapshot()==null){
   Cancel();
   if(started.ElapsedMilliseconds>12000)
    throw new InvalidOperationException("No headset readings. Reconnect both receivers.");
   Thread.Sleep(20);
  }
  // The actual Windows default might still be the last headset switched on
  // (e.g. G935). Move playback to MAIN before opening the capture stream.
  Cancel();
  var initial=Snapshot();
  string playback=devices.Phones[0];
  if(initial.Speakers&&HasSpeakers&&defaults.StartPlayback(devices.Speakers,()=>!stop&&Snapshot().Speakers))
   playback=devices.Speakers;
  else{Cancel();defaults.Playback(playback);}
  Notice="Connecting the guest headset…";
  pump.Attach(1,Wasapi.Output(devices.Phones[1]));
  Cancel();
  if(devices.GuestPid>0&&(app==null||app.HasExited||devices.GuestStarted!=app.StartTime.ToUniversalTime().Ticks))throw AppGone();
  Notice=devices.GuestPid==SharedSettings.MirrorMain?"Mirroring the main headset…":"Opening Windows audio for the guest…";
  bool mirror;string reason;
  using(var self=Process.GetCurrentProcess()){
   var source=GuestCapture.Open(devices.GuestPid,devices.Phones[0],devices.Phones[1],self.Id,
    Wasapi.Loopback,id=>{Cancel();Notice="Mirroring the main headset…";return Wasapi.Mirror(id);},
    out mirror,out reason);
   if(source!=null)pump.Guest(source,mirror);
  }
  Mirroring=mirror;CaptureNote=reason;
  if(app!=null&&app.HasExited)throw AppGone();
  Cancel();
  // The return filter removes this render stream from the guest copy in
  // mirror mode. Other modes never feed the endpoint mix back to the guest.
  pump.Attach(0,Wasapi.Output(devices.Phones[0]));
  if(devices.Voice!=null){
   pump.Attach(2,Wasapi.Output(devices.Voice.Output));
   ProcessAudio.EnsureDedicated(devices.Voice.Output);
   if(devices.UseWindowsMic)defaults.Recording(devices.Voice.Input);
  }
  var check=Stopwatch.StartNew();
  bool wasOff=false;
  while(!stop){
   var s=Snapshot();
   if(s.Speakers&&!wasOff){
    pump.Apply(s);
    HasSpeakers=Audio.Scan().ContainsKey(devices.Speakers);
   }
   wasOff=s.Speakers;
   if(check.ElapsedMilliseconds>=1000){
    if(app!=null&&app.HasExited)throw AppGone();
    defaults.Verify();
    if(devices.Voice!=null)ProcessAudio.EnsureDedicated(devices.Voice.Output);
    if(s.Speakers)HasSpeakers=Audio.Scan().ContainsKey(devices.Speakers);
    check.Restart();
   }
   s=Snapshot();Cancel();
   string target=s.Speakers&&HasSpeakers?devices.Speakers:devices.Phones[0];
   if(playback!=target){
    // When a headset comes on, remove the speakers before any mics can open.
    if(target==devices.Speakers){
     pump.Apply(s);
     if(!defaults.StartPlayback(target,()=>!stop&&Snapshot().Speakers)){
      Cancel();defaults.Playback(devices.Phones[0]);playback=devices.Phones[0];continue;
     }
    }else defaults.Playback(target);
    playback=target;
   }
   Cancel();
   pump.Apply(s);pump.Step();
   Meters(pump);
   Running=true;Thread.Sleep(3);
  }
 }
 void Run(){
  bool timing=false;
  try{
   timing=timeBeginPeriod(1)==0;
   Cancel();Validate();Cancel();
   var defaults=new NativeDefaults(!automated&&devices.UseWindowsMic&&devices.Voice!=null,automated,includeCalls);
   try{
    if(automated){Listen(defaults);return;}
    Process app=null;
    if(devices.GuestPid>0){
     try{app=Process.GetProcessById(devices.GuestPid);}catch(ArgumentException){throw AppGone();}
    }
    using(app)using(var pump=new NativePump(devices,Wasapi.Microphone))Stream(defaults,pump,app);
   }finally{
    if(duck!=null){
     duck.Dispose();
     if(duck.Failure!=0){DuckCode=duck.Failure;DuckFailed=true;}
    }
    // On auto failure the live controller immediately resumes normal
    // routing. Restoring an old speaker snapshot here can leak PC audio.
    bool restore=!automated||(stop&&!handoff);
    Running=false;Notice=restore?"Restoring your audio settings…":"Returning to normal playback…";
    if(restore)Error=defaults.Restore();
   }
  }catch(OperationCanceledException){}
  catch(Exception e){
   // A receiver can disappear while Windows opens or releases its stream.
   // On a requested auto stop, retain any restore failure but skip that noise.
   FailureCode=e.GetBaseException().HResult;
   if(!automated||!stop)Error=(e.Message+"\n"+Error).Trim();
  }
  finally{
   if(timing)timeEndPeriod(1);
   if(automated)SourceMeter=GuestMeter=0;
   OpenMics=0;Holding=false;Running=false;Done=true;
  }
 }
}
