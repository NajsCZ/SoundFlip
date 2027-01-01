// SPDX-License-Identifier: MIT
using System;

// Reproduce unavailable process audio without touching a Windows endpoint.
internal static class GuestCaptureTests {
 static int count;
 static void Check(bool ok,string detail){
  if(!ok)throw new Exception("Guest capture: "+detail);
  count++;
 }
 sealed class Source : IAudioPipe {
  public bool Closed;
  public int BufferFrames{get{return 480;}}
  public bool Discontinuity{get{return false;}}
  public int Read(float[] stereo){
   if(Closed)throw new Exception("Closed source");
   for(int f=0;f<480;f++){stereo[f*2]=0.2f;stereo[f*2+1]=-0.3f;}
   return 480;
  }
  public void Discard(){}
  public int Writable(){throw new Exception("Source not writable");}
  public void Write(float[] stereo,int n){throw new Exception("Source not writable");}
  public void Dispose(){Closed=true;}
 }
 sealed class Headphones : IAudioPipe {
  public bool Closed;
  public int Frames;
  public float Left,Right;
  public int BufferFrames{get{return 480;}}
  public bool Discontinuity{get{return false;}}
  public int Read(float[] stereo){throw new Exception("Headset not readable");}
  public void Discard(){}
  public int Writable(){return BufferFrames;}
  public void Write(float[] stereo,int n){
   Frames+=n;Left=stereo[n*2-2];Right=stereo[n*2-1];
  }
  public void Dispose(){Closed=true;}
 }
 sealed class Fake {
  internal int Proc,Direct,Pid;
  internal bool Exclude,Reject,RejectMirror,Cancel,Mirrored;
  internal string Reason,Target;
  internal readonly Source Music=new Source();
  internal IAudioPipe Open(int pid,string guest="G935"){
   return GuestCapture.Open(pid,"G522",guest,499,delegate(int id,bool exclude){
    Proc++;Pid=id;Exclude=exclude;
    if(Cancel)throw new OperationCanceledException();
    if(Reject)throw new InvalidOperationException("Windows app audio capture failed (0x8000000E).");
    return Music;
   },delegate(string endpoint){
    Direct++;Target=endpoint;
    if(RejectMirror)throw new InvalidOperationException("Mirror unavailable");
    return Music;
   },out Mirrored,out Reason);
  }
 }
 static void Fails(Action action,string expected){
  try{action();}catch(InvalidOperationException e){Check(e.Message.Contains(expected),expected);return;}
  throw new Exception("Expected error "+expected);
 }
 static void Fallback(){
  var f=new Fake{Reject=true};
  var options=new SharedSettings{Phones=new[]{"G522","G935"}};
  var guest=new Headphones();
  using(var pump=new NativePump(new SharedDevices(options,"Desktop speakers"),id=>{throw new Exception("Listen only opened a mic");})){
   var audio=f.Open(0);
   Check(f.Proc==1&&f.Pid==499&&f.Exclude,"All PC sound excludes SoundFlip");
   Check(f.Mirrored&&f.Direct==1&&f.Target=="G522","Mirror MAIN after process failure");
   Check(f.Reason.Contains("8000000E"),"Original activation failure retained");
   pump.Guest(audio,f.Mirrored);pump.Attach(1,guest);
   pump.Apply(new SharedLevels(options,"On","On"));
   for(int i=0;i<8;i++)pump.Step();
   Check(guest.Frames==3840&&Math.Abs(guest.Left-.12)<.0001&&Math.Abs(guest.Right+.18)<.0001,"G522 stereo to guest at factory 60%");
   Check(pump.Peak(2)>0&&pump.Peak(3)>0,"Both meters active");
   pump.Apply(new SharedLevels(options,"On","Off"));pump.Step();
   Check(guest.Left==0&&guest.Right==0,"Power off mutes guest");
  }
  Check(guest.Closed&&f.Music.Closed,"Both streams closed");
 }
 public static int Run(){
  count=0;Fallback();
  var f=new Fake{Reject=true};
  Check(f.Open(SharedSettings.MirrorMain)==f.Music&&f.Mirrored&&f.Proc==0&&f.Reason=="","Mirror bypasses process activation");
  f=new Fake{Reject=true,RejectMirror=true};
  Check(f.Open(SharedSettings.PartnerOnly)==null&&f.Proc+f.Direct==0&&!f.Mirrored,"Partner only bypasses PC audio");
  Fails(()=>f.Open(1024),"8000000E");
  Check(f.Proc==1&&f.Direct==0&&!f.Exclude&&f.Pid==1024,"No app to system fallback");
  Fails(()=>f.Open(0),"Mirror unavailable");
  Check(!f.Mirrored&&f.Reason.Contains("8000000E"),"Both errors available");
  f=new Fake();
  Check(f.Open(0)==f.Music&&!f.Mirrored&&f.Direct==0&&f.Exclude,"All sound success");
  Check(f.Open(1024)==f.Music&&f.Pid==1024&&!f.Exclude&&f.Direct==0,"Single app only");
  Fails(()=>f.Open(499),"SoundFlip");
  Fails(()=>f.Open(-3),"Select");
  Fails(()=>f.Open(0,"g522"),"different headsets");
  f=new Fake{Cancel=true};
  try{f.Open(0);throw new Exception("Expected cancellation");}catch(OperationCanceledException){}
  Check(f.Direct==0,"Cancellation never triggers direct capture");
  return count;
 }
}
