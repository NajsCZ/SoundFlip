// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;

// Exercise the real pump, queues, gates and settings with 10 ms packets.
// No audio device is opened. Capture packets persist until read or discarded.
static class NativePumpTests {
 const int Frames=480;
 static int passed;
 static void Check(bool success,string label){
  if(!success)throw new Exception("Native pump: "+label);
  passed++;
 }
 sealed class Pipe : IAudioPipe {
  readonly bool input;
  readonly float[] data=new float[Frames*2];
  bool pending;
  public bool Closed,Busy,FailClose,FailRead,FailDiscard;
  public int Writes;
  public bool Discontinuity {get;set;}
  public int BufferFrames {get{return Frames;}}
  public Pipe(bool capture){input=capture;}
  void Require(bool capture){
   if(Closed||input!=capture)throw new Exception("Closed or incorrect audio endpoint used.");
  }
  public void Queue(float left,float right){
   Require(true);
   if(pending)throw new Exception("An unread capture packet was overwritten.");
   for(int n=0;n<data.Length;n+=2){data[n]=left;data[n+1]=right;}
   pending=true;
  }
  public void Voice(int block,double hz){
   Require(true);
   if(pending)throw new Exception("Unread microphone packet.");
   for(int n=0;n<Frames;n++)data[2*n]=data[2*n+1]=SpeechDuckingTests.Vowel(block*Frames+n,hz);
   pending=true;
  }
  public void EchoOf(Pipe output){
   Require(true);output.Require(false);
   if(pending)throw new Exception("Unread loopback packet.");
   Array.Copy(output.data,data,data.Length);pending=true;
  }
  public void Discard(){
   Require(true);
   if(FailDiscard)throw new InvalidOperationException("Capture device removed.");
   pending=false;
  }
  public int Read(float[] stereo){
   Require(true);
   if(FailRead)throw new InvalidOperationException("USB microphone disconnected.");
   if(!pending)return 0;
   pending=false;Array.Copy(data,stereo,data.Length);return Frames;
  }
  public int Writable(){Require(false);return Busy?0:Frames;}
  public void Write(float[] stereo,int frames){
   if(frames!=Frames||Writable()==0)throw new Exception("Incorrect render write.");
   Writes++;Array.Copy(stereo,data,data.Length);
  }
  public bool Is(float left=0,float right=0){
   if(Writes==0)return false;
   for(int i=0;i<data.Length;i++)
    if(!(Math.Abs(data[i]-(i%2==0?left:right))<0.00002f))return false;
   return true;
  }
  public void Dispose(){
   if(Closed)throw new Exception("Endpoint closed twice.");
   Closed=true;
   if(FailClose)throw new InvalidOperationException("Simulated close error.");
  }
 }
 sealed class Rig : IDisposable {
  public readonly SharedSettings S=new SharedSettings();
  public readonly NativePump Pump;
  public readonly Pipe Host=new Pipe(false),Guest=new Pipe(false),Chat=new Pipe(false),PC=new Pipe(true);
  public readonly Pipe[] Mic=new Pipe[2];
  public int FailOpen=-1;
  public readonly int[] Opens={0,0};
  public Rig(bool chat=true,bool mirror=false,bool factory=false,bool host=true){
   S.Phones=new[]{"G522","G935"};S.Mics=new[]{"a","b"};
   if(!factory){
    S.Mic[0]=S.Mic[1]=true;S.Volume[0]=S.Volume[1]=100;
    S.Voice=new Bridge("send","return","Recording","Playback",false);
    S.SendVoice=true;
   }
   Pump=new NativePump(new SharedDevices(S,"speakers"),Open);
   if(host)Pump.Attach(0,Host);
   Pump.Attach(1,Guest);Pump.Guest(PC,mirror);
   if(chat)Pump.Attach(2,Chat);
  }
  Pipe Open(string id){
   int i=Array.IndexOf(S.Mics,id);
   if(i<0||Active(i))throw new Exception("Unexpected microphone open.");
   Opens[i]++;
   if(i==FailOpen)throw new InvalidOperationException("Microphone in exclusive use.");
   return Mic[i]=new Pipe(true);
  }
  public bool Active(int i){return Mic[i]!=null&&!Mic[i].Closed;}
  public void Apply(string a="On",string b="On"){Pump.Apply(new SharedLevels(S,a,b));}
  public void Voice(bool main,bool guest){
   for(int k=0;k<16;k++){
    if(Active(0)){if(main)Mic[0].Voice(k,130);else Mic[0].Queue(0,0);}
    if(Active(1)){if(guest)Mic[1].Voice(k,225);else Mic[1].Queue(0,0);}
    PC.Queue(0,0);Pump.Step();
   }
  }
  public void Feed(float a=0,float b=0,float left=0,float right=0,int packets=4){
   for(int n=0;n<packets;n++){
    if(Active(0))Mic[0].Queue(a,a);
    if(Active(1))Mic[1].Queue(b,b);
    PC.Queue(left,right);Pump.Step();
   }
  }
  public void Dispose(){Pump.Dispose();}
 }
 static void Mirror(){
  using(var r=new Rig(chat:false,mirror:true,factory:true)){
   r.Apply();
   Check(r.S.Voice==null&&!r.S.SendVoice&&!r.S.Mic[0]&&!r.S.Mic[1]&&r.S.Volume[1]==60,
         "factory local-only settings with microphones off");
   r.Feed(0,0,0.25f,-0.5f);
   Check(!r.Active(0)&&!r.Active(1)&&r.Host.Is()&&r.Guest.Is(0.15f,-0.30f),
         "G522 stereo playback reaches G935 at factory volume without reopening a microphone");
   Check(r.Pump.Peak(2)==0.5f&&Math.Abs(r.Pump.Peak(3)-0.30f)<0.00002f,
         "raw and rendered levels include negative right channel");
   r.S.Mic[1]=true;r.S.Volume[0]=100;r.Apply();
   r.Feed(0,0,-0.65f,0.10f);
   Check(r.Active(1)&&r.Host.Is()&&r.Guest.Is(-0.39f,0.06f),
         "G935 mic can open while shared playback continues");
   Check(r.Pump.Peak(2)==0.65f&&Math.Abs(r.Pump.Peak(3)-0.39f)<0.00002f,
         "raw and rendered levels include negative left channel");
   r.S.Mic[0]=true;r.Apply();r.Feed(0.2f,0.4f);
   Check(r.Active(0)&&r.Active(1)&&r.Host.Is(0.4f,0.4f)&&r.Guest.Is(0.12f,0.12f),
         "both microphones reach their respective partners in local mirror");
   Check(r.Pump.Peak(1)==0.4f&&r.Pump.Peak(0)==0.2f,"G935 and G522 meters independent in mirror");
   r.S.Volume[1]=0;r.Apply();r.Feed(0,0,0.75f,-0.25f);
   Check(!r.Active(0)&&r.Pump.Peak(2)==0.75f&&r.Pump.Peak(3)==0&&r.Guest.Is(),
         "muted guest meter independent of capture");
  }
  using(var r=new Rig(mirror:true)){
   r.Apply();r.Feed(0.1f,0.2f);
   Check(r.Active(0)&&r.Active(1)&&r.Host.Is(0.2f,0.2f)&&r.Guest.Is(0.1f,0.1f)&&r.Chat.Is(0.30f,0.30f),
         "chat gets both voices while each listener hears the partner");
   r.S.Talk=false;r.Apply();r.Feed(0.1f,0.2f);
   Check(r.Host.Is()&&r.Guest.Is()&&r.Chat.Is(0.30f,0.30f),
         "chat-only voices cannot leak to either endpoint");
   r.S.Talk=true;r.S.SendVoice=false;r.Apply();r.Feed(0.1f,0.2f);
   Check(r.Active(1)&&r.Host.Is(0.2f,0.2f)&&r.Guest.Is(0.1f,0.1f)&&r.Chat.Is(),
         "leaving chat while keeping both local mics");
  }
  using(var r=new Rig(chat:false,mirror:true,host:false)){
   r.Apply();r.Feed(0.1f,0.2f,0.15f,-0.25f);
   Check(!r.Active(1)&&r.Host.Writes==0&&r.Guest.Is(0.25f,-0.15f),"no guest mic without a main return output");
  }
  // Original failing combination: local-only, G522 continuous, G935 voice
  // activated, mirroring G522 to G935 at the normal guest volume.
  using(var r=new Rig(chat:false,mirror:true,factory:true)){
   r.S.Mic[0]=r.S.Mic[1]=r.S.Auto[1]=true;
   r.Apply();r.Feed(0.1f,0.001f);
   Check(r.Active(1)&&r.Pump.Peak(1)==0.001f&&r.Host.Is()&&r.Guest.Is(0.06f,0.06f),
         "G935 raw meter works below the voice threshold");
   r.Feed(0.1f,0.2f);
   Check(r.Host.Is(0.13f,0.13f)&&r.Guest.Is(0.06f,0.06f),"G935 Auto and G522 Mic on can talk together");
   r.Apply("On","Off");r.Pump.Step();
   Check(!r.Active(0)&&!r.Active(1)&&r.Host.Is()&&r.Guest.Is(),"local mics close when G935 goes off");
   r.Apply();r.Feed(0.1f,0.2f);
   Check(r.Host.Is(0.13f,0.13f)&&r.Guest.Is(0.06f,0.06f),"return of G935 restores both local mics");
  }
  using(var r=new Rig(chat:false,mirror:true)){
   r.Apply();
   for(int n=0;n<16;n++){
    r.Mic[0].Queue(0.12f,0.12f);
    float speech=n%2==0?0.31f:-0.17f;
    r.Mic[1].Queue(speech,speech);
    r.PC.EchoOf(r.Host);r.Pump.Step();
    if(n>=4)Check(r.Guest.Is(0.12f,0.12f),"remove returned guest speech only "+n);
   }
   r.S.Mic[1]=false;r.Apply();
   for(int n=0;n<5;n++){
    r.Mic[0].Queue(0.12f,0.12f);r.PC.EchoOf(r.Host);r.Pump.Step();
    Check(r.Host.Is()&&r.Guest.Is(0.12f,0.12f),"no delayed guest return on mute "+n);
   }
  }
  using(var r=new Rig(chat:false,mirror:true,factory:true)){
   r.Apply();r.Feed(0,0,-0.7f,0.2f);
   r.Guest.Busy=true;
   long later=Stopwatch.GetTimestamp()+Stopwatch.Frequency;
   r.Pump.Step(later);
   Check(r.Pump.Peak(2)<0.004f&&r.Pump.Peak(3)<0.003f,
         "meters decay without capture packets or writable render space");
   r.Pump.Step(later+2*Stopwatch.Frequency);
   Check(r.Pump.Peak(2)==0&&r.Pump.Peak(3)==0,"meters settle at silence");
  }
 }
 static void LowerPC(){
  using(var r=new Rig(chat:false,mirror:true,factory:true)){
   r.S.Duck=30;r.S.Volume[0]=r.S.Volume[1]=100;
   r.Apply();r.Feed(0,0,.4f,-.5f);
   Check(r.Pump.DuckRequest==-1&&r.Pump.OpenMask==0,"preference alone does not open a mic");
   r.S.Mic[0]=r.S.Mic[1]=true;r.Apply();r.Feed(0,0,.4f,-.5f);
   Check(r.Pump.DuckRequest==0,"loud PC audio does not trigger reduction");
   r.Voice(true,false);r.Feed(.09f,0);Check(r.Pump.DuckRequest==30&&r.Guest.Is(.09f,.09f),"MAIN triggers without lowering partner");
   r.S.Gain[0]=0;r.Apply();r.Feed(.7f,0);
   Check(r.Pump.DuckRequest==0,"muted MAIN no longer triggers");
   r.Voice(false,true);r.Feed(0,.1f);Check(r.Pump.DuckRequest==30&&r.Host.Is(.1f,.1f),"guest triggers without lowering partner");
   r.S.Gain[0]=100;r.Apply();r.Voice(true,true);r.Feed(.1f,.1f);
   Check(r.Pump.DuckRequest==30,"both talking do not double reduction");
   r.S.Duck=60;r.Apply();r.Feed(.1f,.08f);
   Check(r.Pump.DuckRequest==60,"slider is live");
   r.S.Duck=0;r.Apply();r.Feed(.2f,.2f);Check(r.Pump.DuckRequest==-1,"off is immediate");
   r.S.Duck=30;r.Apply();r.Feed(0,0);Check(r.Pump.DuckRequest==0,"fresh speech required on re-enable");
   r.Apply("On","Off");r.Feed(.1f,.1f);Check(r.Pump.DuckRequest==-1,"restore on power-off");
  }
  using(var r=new Rig()){
   r.Apply();long t=Stopwatch.Frequency;
   r.Mic[0].Discontinuity=r.Mic[1].Discontinuity=true;
   r.Mic[0].Queue(.1f,.1f);r.Mic[1].Queue(.1f,.1f);r.Pump.Step(t);
   Check(r.Pump.MicGaps[0]==0&&r.Pump.MicGaps[1]==0,"initial device flag separated from a real gap");
   r.Mic[0].Discontinuity=r.Mic[1].Discontinuity=false;
   for(int k=1;k<=12;k++){r.Mic[0].Queue(0,0);r.Pump.Step(t+k*t/100);}
   Check(r.Pump.GapMask==2&&r.Pump.PacketGaps[0]==0&&r.Pump.PacketGaps[1]==1,"open GUEST with missing frames");
   r.Mic[1].Queue(0,0);r.Pump.Step(t+13*t/100);
   Check(r.Pump.LongestPacketGap[1]>=129&&r.Pump.GapMask==0,"recovery duration measured");
   r.S.Mic[1]=false;r.Apply();r.Pump.Step(3*t);
   Check(r.Pump.PacketGaps[1]==1,"intentional mute is not a packet gap");
  }
 }
 static void Rechecking(){
  using(var r=new Rig(chat:false,mirror:true,factory:true)){
   r.S.Mic[0]=r.S.Mic[1]=true;r.S.Volume[0]=r.S.Volume[1]=100;
   r.Apply();r.Feed(0.1f,0.2f);
   Check(r.Pump.OpenMask==3&&r.Host.Is(0.2f,0.2f)&&r.Guest.Is(0.1f,0.1f),"established conversation");
   r.S.Disarm();
   var hold=new SharedLevels(r.S,"On","Checking",true,true,true);
   for(int i=0;i<5;i++){
    r.Pump.Apply(hold.ContinueLocal(3));r.Feed(0.1f,0.2f);
    Check(r.Opens[0]==1&&r.Opens[1]==1&&r.Host.Is(0.2f,0.2f)&&r.Guest.Is(0.1f,0.1f),"unbroken local voices during a short check");
   }
   r.Mic[1].FailRead=true;r.Pump.Step();
   r.Pump.Step(Stopwatch.GetTimestamp()+3L*Stopwatch.Frequency);
   Check(r.Pump.MicErrors[1]==1&&r.Pump.OpenMask==1&&r.Opens[1]==1,"failed mic stays closed on recheck");
   // Use zero-center stereo first so the digital return filter cannot
   // mistake a constant PC signal for the previous centered test voice.
   r.Pump.Apply(hold.PlaybackOnly);r.Feed(0,0,0.13f,-0.13f);
   Check(r.Pump.OpenMask==0&&r.Host.Is()&&r.Guest.Is(0.13f,-0.13f),"deadline leaves PC sound only");
   r.Feed(0,0,0.13f,-0.1f,24);
   Check(r.Guest.Is(0.13f,-0.1f),"stereo intact after echo tail");
   r.Pump.Apply(hold.ContinueLocal(3));r.Pump.Step();
   Check(r.Pump.OpenMask==0&&r.Opens[0]==1&&r.Opens[1]==1,"stale permission cannot reopen mics");
   r.S.Mic[0]=r.S.Mic[1]=true;r.Apply();r.Feed(0.1f,0.2f);
   Check(r.Pump.OpenMask==3&&r.Opens[0]==2&&r.Opens[1]==2&&r.Host.Is(0.2f,0.2f),"confirmed restart");
  }
 }
 static void Recovery(){
  using(var r=new Rig(chat:false,mirror:true)){
   r.FailOpen=1;r.Apply();r.Feed(0.1f,0,0.2f,-0.2f);
   Check(!r.Active(1)&&r.Active(0)&&r.Pump.MicIssue(1)!=""&&r.Pump.MicIssue(0)=="","open failure isolated");
   Check(r.Host.Is()&&r.Guest.Is(0.3f,-0.1f),"USB mic failure leaves partner and music intact");
   r.FailOpen=-1;r.Apply();r.Apply();
   Check(r.Opens[1]==1,"settings updates cannot bypass mic cooldown");
   r.Pump.Step(Stopwatch.GetTimestamp()+3L*Stopwatch.Frequency);
   Check(r.Active(1)&&r.Opens[1]==2&&r.Pump.MicIssue(1)=="","independent guest retry succeeds");
   r.Feed(0,0.21f);Check(r.Host.Is(0.21f,0.21f),"recovered guest audible");
   r.Mic[1].FailRead=true;r.Pump.Step();
   Check(!r.Active(1)&&r.Active(0)&&r.Host.Is()&&r.Pump.Peak(1)==0&&r.Pump.MicIssue(1)!="","read failure clears voice");
   r.S.Mic[1]=false;r.Apply();
   r.Pump.Step(Stopwatch.GetTimestamp()+6L*Stopwatch.Frequency);
   Check(r.Opens[1]==2&&r.Pump.MicIssue(1)=="","mute cancels retry");
  }
  using(var r=new Rig()){
   r.Apply();r.Feed(0.2f,0.1f,0.18f,-0.08f);
   r.Mic[0].FailDiscard=true;r.S.Auto[0]=true;r.Apply();
   r.Feed(0,0.1f,0.18f,-0.08f,1);
   Check(!r.Active(0)&&r.Active(1)&&r.Host.Is(0.1f,0.1f)&&r.Guest.Is(0.18f,-0.08f)&&r.Chat.Is(0.1f,0.1f),
    "failed main discard removes only main from local and bridge queues");
   r.S.Mic[0]=false;r.Apply();r.S.Mic[0]=true;r.Apply();
   Check(r.Active(0)&&r.Pump.MicIssue(0)=="","explicit re-enable reconnects");
  }
 }
 static void Routes(){
  using(var r=new Rig()){
   r.S.Volume=new[]{40,60};r.S.Gain=new[]{150,50};r.Apply();
   r.Feed(0.1f,0.2f,0.25f,-0.05f);
   Check(r.Host.Is(0.04f,0.04f),"host hears only guest speech");
   Check(r.Guest.Is(0.24f,0.06f),"guest hears host and stereo PC");
   Check(r.Chat.Is(0.25f,0.25f),"both scaled voices, no PC in chat");
   Check(r.Pump.Peak(0)==0.1f&&r.Pump.Peak(1)==0.2f,"independent raw meters");
   r.S.Gain[0]=50;r.S.Gain[1]=125;r.Apply();
   r.Feed(0.1f,0.2f,0.25f,-0.05f);
   Check(r.Chat.Is(0.3f,0.3f)&&r.Host.Is(0.1f,0.1f)&&r.Guest.Is(0.18f,0),"live gain changes");
   int writes=r.Chat.Writes;r.Chat.Busy=true;
   r.Feed(0.2f,0.1f);
   Check(r.Chat.Writes==writes&&r.Host.Is(0.05f,0.05f)&&r.Guest.Is(0.06f,0.06f),"busy chat cannot block either monitor");
   r.Chat.Busy=false;r.S.Talk=false;r.Apply();
   r.Feed(0.2f,0.1f,0.1f,-0.2f);
   Check(r.Host.Is()&&r.Guest.Is(0.06f,-0.12f)&&r.Chat.Is(0.225f,0.225f),"chat without local speech");
   r.S.SendVoice=false;r.Apply();
   Check(!r.Active(0)&&!r.Active(1),"both unrouted microphones physically closed");
   r.Feed(0,0,0.1f,-0.2f,1);
   Check(r.Chat.Is()&&r.Guest.Is(0.06f,-0.12f),"disabling chat clears pending speech and keeps PC");
   r.S.Talk=true;r.S.Volume[0]=0;r.Apply();r.Feed(0.2f);
   Check(r.Active(0)&&!r.Active(1)&&r.Host.Is()&&r.Guest.Is(0.06f,0.06f)&&r.Chat.Is(),"guest-only monitor");
   r.S.Volume[0]=100;r.S.Volume[1]=0;r.Apply();r.Feed(0,0.2f);
   Check(!r.Active(0)&&r.Active(1)&&r.Host.Is(0.25f,0.25f)&&r.Guest.Is()&&r.Chat.Is(),"host-only monitor");
  }
  using(var r=new Rig(false)){
   r.S.Talk=false;r.Apply();r.Feed(0,0,0.2f,-0.1f);
   Check(!r.Active(0)&&!r.Active(1)&&r.Host.Is()&&r.Guest.Is(0.2f,-0.1f),"missing chat output never opens a mic");
  }
 }
 static void PowerAndMute(){
  using(var r=new Rig()){
   r.Apply();r.Feed(0.1f,0.2f,0.3f,-0.3f);
   var guest=r.Mic[1];r.S.Mic[1]=false;r.Apply();
   r.Feed(0.1f,0,0.3f,-0.3f,1);
   Check(guest.Closed&&r.Pump.Peak(1)==0&&r.Host.Is()&&r.Chat.Is(0.1f,0.1f),"immediate guest mute");
   r.S.Mic[1]=true;r.S.Gain[0]=0;r.Apply();r.Feed(0,0.2f);
   Check(!r.Active(0)&&r.Active(1)&&guest!=r.Mic[1]&&r.Chat.Is(0.2f,0.2f),"gain zero closes host mic");
   r.S.Gain[0]=100;r.Apply("On","Off");r.Feed(0.1f,0,0.3f,-0.3f);
   Check(r.Active(0)&&!r.Active(1)&&r.Host.Is()&&r.Guest.Is()&&r.Chat.Is(0.1f,0.1f),"guest powered off");
   r.Apply("Off","On");r.Feed(0,0.2f,0.3f,-0.3f);
   Check(!r.Active(0)&&r.Active(1)&&r.Host.Is()&&r.Guest.Is(0.3f,-0.3f)&&r.Chat.Is(0.2f,0.2f),"host powered off");
   r.Apply("Off","Off");r.Feed(0,0,0.4f,0.25f,1);
   Check(!r.Active(0)&&!r.Active(1)&&r.Host.Is()&&r.Guest.Is()&&r.Chat.Is(),"both off silence immediately");
   r.PC.Queue(0.2f,0.3f);r.Apply();r.Pump.Step();
   for(int n=0;n<4;n++){
    r.Feed(0,0,0,0,1);
    Check(r.Guest.Is()&&r.Host.Is()&&r.Chat.Is(),"no replay after power cycle "+n);
   }
   r.Apply("Unknown","Unknown");
   Check(!r.Active(0)&&!r.Active(1),"unconfirmed power cannot arm microphones");
  }
 }
 static void Automatic(){
  using(var r=new Rig()){
   r.S.Auto[0]=r.S.Auto[1]=true;r.Apply();r.Feed(0.002f,0.1f);
   Check(r.Host.Is(0.1f,0.1f)&&r.Guest.Is()&&r.Chat.Is(0.1f,0.1f),"independent automatic gates");
   r.Feed(0.2f,0.1f);
   Check(r.Chat.Is(0.3f,0.3f)&&r.Guest.Is(0.2f,0.2f),"simultaneous automatic voices");
   r.Mic[1].Discontinuity=true;r.Feed(0.2f,0,0,0,1);r.Mic[1].Discontinuity=false;
   Check(r.Host.Is()&&r.Chat.Is(0.2f,0.2f),"dropout clears just the affected microphone");
   r.S.SendVoice=false;r.Apply();r.Feed(0.15f,0.05f);
   r.Mic[0].Queue(0.3f,0.3f);r.Mic[1].Queue(0.4f,0.4f);
   r.S.SendVoice=true;r.Apply();r.Pump.Step();
   for(int n=0;n<4;n++){
    r.Feed(0,0,0,0,1);
    Check(r.Chat.Is(),"new chat route cannot leak queued or delayed speech "+n);
   }
   r.S.Auto[0]=false;r.Apply();r.Feed(0.002f);
   Check(r.Guest.Is(0.002f,0.002f)&&r.Chat.Is(0.002f,0.002f),"manual host bypass");
   r.S.Auto[0]=true;r.Apply();r.Feed(0.002f);
   Check(r.Guest.Is()&&r.Chat.Is(),"automatic reset clears manual samples");
  }
 }
 static void Cleanup(){
  foreach(bool fail in new[]{false,true}){
   var r=new Rig();r.Apply();r.Feed(0.1f,0.2f);
   r.Mic[0].FailClose=fail;bool threw=false;
   try{r.Dispose();}catch(InvalidOperationException){threw=true;}
   Check(threw==fail&&r.Mic[0].Closed&&r.Mic[1].Closed&&r.PC.Closed&&r.Chat.Closed&&r.Guest.Closed&&r.Host.Closed,
      "cleanup completes even after a close error "+fail);
   r.Dispose();
  }
 }
 public static int Run(){
  passed=0;Routes();Mirror();PowerAndMute();Automatic();Recovery();Cleanup();Rechecking();LowerPC();return passed;
 }
}
