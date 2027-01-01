// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Threading;

// One instance per microphone, 48 kHz interleaved stereo. Return the raw
// peak even when the gate is closed so the caller can show an input meter.
sealed class VoiceGate {
 const int Window=192,Attack=48,Lookahead=Window+Attack,Hold=9600,Release=1680;
 const double OpenPower=0.00003162278,ClosePower=0.00000630957; // -45 / -52 dBFS
 readonly float[] history=new float[Window],delay=new float[2*Lookahead];
 int cursor,head,remaining;
 double sum,gain;
 bool active;
 public void Reset(){
  Array.Clear(history,0,history.Length);Array.Clear(delay,0,delay.Length);
  cursor=head=remaining=0;sum=gain=0;active=false;
 }
 static float Sample(float x){
  return float.IsNaN(x)||float.IsInfinity(x)?0:Math.Min(1,Math.Max(-1,x));
 }
 public float Process(float[] stereo,int frames,bool automatic){
  if(stereo==null)throw new ArgumentNullException("stereo");
  if(frames<0||frames>stereo.Length/2)throw new ArgumentOutOfRangeException("frames");
  if(!automatic&&active)Reset();
  active=automatic;
  float peak=0;
  for(int i=0;i<frames*2;i+=2){
   float l=Sample(stereo[i]),r=Sample(stereo[i+1]);
   peak=Math.Max(peak,Math.Max(Math.Abs(l),Math.Abs(r)));
   if(!automatic)continue;
   float energy=(l*l+r*r)*0.5f;
   sum+=((double)energy-history[cursor]);history[cursor]=energy;
   if(++cursor==Window)cursor=0;
   if(sum>=Window*(remaining>0?ClosePower:OpenPower))remaining=Hold;
   else if(remaining>0)remaining--;
   gain=remaining>0?Math.Min(1,gain+1.0/Attack):Math.Max(0,gain-1.0/Release);
   // Five milliseconds of lookahead preserve the opening consonant.
   stereo[i]=delay[head]*(float)gain;stereo[i+1]=delay[head+1]*(float)gain;
   delay[head]=l;delay[head+1]=r;
   head+=2;if(head==delay.Length)head=0;
  }
  return peak;
 }
}

// Verify a user-selected return BEFORE sending a single microphone sample.
// No volume/default changes, no files and no playback of the captured data.
// Successful correlation proves connectivity, not exclusive use of a device.
static class BridgeProbe {
 const int Rate=48000,Length=3840,Quiet=2400,Guard=480;
 const double MaxNoise=0.0025;
 static readonly float[] reference=MakeTone();
 internal static float[] MakeTone(){
  var tone=new float[Length];
  // 80 ms linear frequency sweep, 500-3700 Hz with 5 ms raised-cosine ramps.
  for(int n=0;n<Length;n++){
   double t=n/(double)Rate;
   double phase=2*Math.PI*t*(500+20000*t);
   int edge=Math.Min(n,Length-1-n);
   double fade=edge<240?(1-Math.Cos(Math.PI*edge/240))/2:1;
   tone[n]=(float)(0.03*fade*Math.Sin(phase));
  }
  return tone;
 }
 static bool QuietEnough(float[] data,int from,int end,double max){
  // Check in short blocks so a burst of unrelated audio is not averaged
  // away by a long period of silence.
  while(from<end){
   int count=Math.Min(480,end-from);
   double power=0;
   for(int n=0;n<count;n++){double x=data[from++];power+=x*x;}
   if(!(power<=max*max*count))return false;
  }
  return true;
 }
 static double Correlation(float[] data,int offset,int first,int end,int stride){
  double dot=0,a=0,b=0;
  for(int i=first;i<end;i+=stride){
   double x=data[offset+i],y=reference[i];
   dot+=x*y;a+=x*x;b+=y*y;
  }
  // Reject silence and very low level bleed. Verify both halves below.
  return a<1e-6*((end-first)/stride)?0:dot/Math.Sqrt(a*b);
 }
 internal static bool Matches(float[] data,int count,int before){
  if(data==null||count>data.Length||before<Quiet||before>count-Length-Quiet)return false;
  for(int i=0;i<count;i++)if(!(Math.Abs(data[i])<=1))return false;
  // Search actual capture time, independent of both endpoints' buffer
  // lengths. Coarse search every fourth sample, then refine at 48 kHz.
  int last=count-Length-Quiet,best=before;
  double score=0;
  for(int i=before;i<=last;i+=4){
   double c=Math.Abs(Correlation(data,i,0,Length,4));
   if(c>score){best=i;score=c;}
  }
  if(score<0.55)return false;
  for(int i=Math.Max(before,best-4);i<=Math.Min(last,best+4);i++){
   double a=Correlation(data,i,0,Length/2,1),b=Correlation(data,i,Length/2,Length,1);
   if(Math.Abs(a)<0.73||Math.Abs(b)<0.73||a*b<0)continue;
   if(QuietEnough(data,0,i-Guard,MaxNoise)&&QuietEnough(data,i+Length+Guard,count,MaxNoise))return true;
  }
  return false;
 }
 static void CancelIfRequested(Func<bool> cancel){
  if(cancel!=null&&cancel())throw new OperationCanceledException();
 }
 static void RequireSpareOutput(Bridge voice){
  for(int role=0;role<3;role++){
   string current;
   try{current=Audio.Default(role);}
   catch(Exception ex){throw new InvalidOperationException("Cannot verify the Windows playback devices. Check Sound settings and try again.",ex);}
   if(String.IsNullOrWhiteSpace(current)||String.Equals(current,voice.Output,StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Choose a spare voice output. It cannot be the default Windows playback or communications device.");
  }
 }
 public static void Check(Bridge voice,Func<bool> cancel){
  CancelIfRequested(cancel);
  if(voice==null||String.IsNullOrWhiteSpace(voice.Input)||String.IsNullOrWhiteSpace(voice.Output))
   throw new InvalidOperationException("Choose a voice output and its matching recording input.");
  RequireSpareOutput(voice);
  var samples=new float[Rate];
  var input=new float[1920];
  var output=new float[960];
  int captured=0,before=0,played=0;
  try{
   using(var send=Wasapi.Output(voice.Output))
   using(var receive=Wasapi.Microphone(voice.Input)){
    var clock=Stopwatch.StartNew();
    while(clock.ElapsedMilliseconds<880&&captured<samples.Length){
     CancelIfRequested(cancel);
     int n=receive.Read(input);
     if(receive.Discontinuity&&before!=0)
      throw new InvalidOperationException("The voice return dropped audio during the check. Reconnect it and try again.");
     for(int i=0;i<n&&captured<samples.Length;i++)samples[captured++]=0.5f*(input[2*i]+input[2*i+1]);
     int write=Math.Min(output.Length/2,send.Writable());
     if(write>0){
      if(before==0&&captured>=Quiet){
       if(!QuietEnough(samples,0,captured,MaxNoise))
        throw new InvalidOperationException("Other audio is playing on the voice return. Choose a dedicated, quiet device and try again.");
       RequireSpareOutput(voice);CancelIfRequested(cancel);
       before=captured;
      }
      for(int i=0;i<write;i++){
       float value=before>0&&played<Length?reference[played++]:0;
       output[2*i]=output[2*i+1]=value;
      }
      send.Write(output,write);
     }
     Thread.Sleep(3);
    }
   }
   CancelIfRequested(cancel);
   if(played!=Length||!Matches(samples,captured,before))
    throw new InvalidOperationException("No clear test tone came back. Check the selected voice output, return input and their volume levels. Microphones were not sent.");
   RequireSpareOutput(voice);CancelIfRequested(cancel);
  }finally{
   Array.Clear(samples,0,samples.Length);Array.Clear(input,0,input.Length);
  }
 }
}
