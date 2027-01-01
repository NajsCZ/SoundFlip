// SPDX-License-Identifier: MIT
using System;

// Interleaved float stereo at 48 kHz. A single worker owns this mixer.
// Headset 1 already plays Windows audio directly. Only the guest can
// receive the captured PC stream. Never feed playback to the voice output.
sealed class NativeMix {
 const int Reserve=720; // 15 ms to absorb the Windows capture/render packet offset.
 const int Capacity=4096, Mask=Capacity-1;

 // Each edge needs a separate clock and read position. A stalled chat output
 // must not delay local monitoring or exhaust another destination's queue.
 sealed class Route {
  readonly float[] samples=new float[2*Capacity];
  int first,count,delay,ramp;
  double phase,drift;
  float goal,gain,delta;
  bool primed;

  public void Clear(){
   first=count=delay=ramp=0;
   phase=drift=0;gain=goal;primed=false;
   Array.Clear(samples,0,samples.Length);
  }
  public void Set(float level){
   if(goal==level)return;
   goal=level;
   if(goal==0){Clear();return;}
   if(!primed){gain=goal;ramp=0;return;}
   ramp=240; // A 5 ms ramp for ordinary volume adjustments. Mute is immediate.
   delta=(goal-gain)/ramp;
  }
  public void Feed(float[] source,int frames,bool mono){
   if(goal==0||frames==0)return;
   if(!primed){
    delay=Reserve;phase=drift=0;primed=true;gain=goal;ramp=0;
   }
   int start=0;
   if(frames+count>Capacity){
    // Retain recent samples rather than replaying a backlog after a stall.
    start=Math.Max(0,frames-Capacity);
    int keep=Math.Min(Reserve,Capacity-(frames-start));
    first=(first+count-keep)&Mask;count=keep;phase=drift=0;
    delay=0;
   }
   int pos=(first+count)&Mask;
   for(int f=start;f<frames;f++){
    float l=Clean(source[2*f]),r=Clean(source[2*f+1]);
    if(mono)l=r=(l+r)*0.5f;
    samples[2*pos]=l;samples[2*pos+1]=r;
    pos=(pos+1)&Mask;
   }
   count+=frames-start;
  }
  public void Add(float[] output,int frames){
   if(!primed||frames==0)return;
   int f=Math.Min(frames,delay);
   delay-=f;
   if(f==frames)return;
   // Smooth the queue depth across packets. A small clock mismatch changes
   // interpolation speed continuously rather than dropping entire packets.
   double error=count-phase-(frames-f)-Reserve;
   drift+=(error-drift)*Math.Min(1.0,(frames-f)/24000.0);
   double excess=drift-Math.Max(-48,Math.Min(48,drift));
   double step=1+Math.Max(-0.008,Math.Min(0.008,excess/72000.0));
   for(;f<frames;f++){
    if(count<=0){count=0;primed=false;break;}
    if(ramp>0){gain+=delta;if(--ramp==0)gain=goal;}
    int a=2*first,b=count<2?a:2*((first+1)&Mask);
    float t=(float)phase;
    output[2*f]  +=gain*(samples[a]  +t*(samples[b]  -samples[a]));
    output[2*f+1]+=gain*(samples[a+1]+t*(samples[b+1]-samples[a+1]));
    phase+=step;
    int advance=(int)phase;
    phase-=advance;
    first=(first+advance)&Mask;
    count-=advance;
   }
   if(count<0){count=0;primed=false;}
  }
 }

 readonly Route toFirst=new Route(),toSecond=new Route(),pcToSecond=new Route();
 readonly Route firstToChat=new Route(),secondToChat=new Route();

 public void Clear(){
  toFirst.Clear();toSecond.Clear();pcToSecond.Clear();
  firstToChat.Clear();secondToChat.Clear();
 }
 public void ResetSource(int source){
  if(source==0){toSecond.Clear();firstToChat.Clear();}
  else if(source==1){toFirst.Clear();secondToChat.Clear();}
  else if(source==2)pcToSecond.Clear();
  else throw new ArgumentOutOfRangeException("source");
 }
 static float Clean(float x){
  if(float.IsNaN(x)||float.IsInfinity(x))return 0;
  return x>1?1:x< -1?-1:x;
 }
 static float Limit(float x){
  // Sum both voices first. Neither microphone takes priority over the other.
  float peak=Math.Abs(x);
  if(peak<=0.8f)return x;
  if(float.IsNaN(peak)||float.IsInfinity(peak))return 0;
  float excess=peak-0.8f;
  float limited=0.8f+0.2f*excess/(0.2f+excess);
  return x<0?-limited:limited;
 }
 static float Scale(int percent,int max){
  return Math.Max(0,Math.Min(max,percent))*0.01f;
 }
 public void Configure(bool firstOn,bool secondOn,bool firstMic,bool secondMic,
                       bool talk,bool sendVoice,bool guestPC,int firstVolume,int secondVolume,
                       int firstMicVolume=100,int secondMicVolume=100){
  float host=firstOn?Scale(firstVolume,100):0;
  float guest=secondOn?Scale(secondVolume,100):0;
  float mic1=firstOn&&firstMic?Scale(firstMicVolume,150):0;
  float mic2=secondOn&&secondMic?Scale(secondMicVolume,150):0;
  toFirst.Set(talk?host*mic2:0);
  toSecond.Set(talk?guest*mic1:0);
  pcToSecond.Set(guestPC?guest:0);
  firstToChat.Set(sendVoice?mic1:0);
  secondToChat.Set(sendVoice?mic2:0);
 }
 static void Check(float[] samples,int frames){
  if(samples==null)throw new ArgumentNullException("stereo");
  if(frames<0||frames>samples.Length/2)throw new ArgumentOutOfRangeException("frames");
 }
 // Sources: 0 = host mic, 1 = guest mic, 2 = PC or selected application.
 public void Push(int source,float[] stereo,int frames){
  Check(stereo,frames);
  switch(source){
   case 0:toSecond.Feed(stereo,frames,true);firstToChat.Feed(stereo,frames,true);break;
   case 1:toFirst.Feed(stereo,frames,true);secondToChat.Feed(stereo,frames,true);break;
   case 2:pcToSecond.Feed(stereo,frames,false);break;
   default:throw new ArgumentOutOfRangeException("source");
  }
 }
 // Destinations: 0 = host monitor, 1 = guest, 2 = mixed microphones only.
 public void Pull(int destination,float[] stereo,int frames){
  Check(stereo,frames);
  Array.Clear(stereo,0,2*frames);
  switch(destination){
   case 0:toFirst.Add(stereo,frames);break;
   case 1:toSecond.Add(stereo,frames);pcToSecond.Add(stereo,frames);break;
   case 2:firstToChat.Add(stereo,frames);secondToChat.Add(stereo,frames);break;
   default:throw new ArgumentOutOfRangeException("destination");
  }
  for(int n=0;n<2*frames;n++)stereo[n]=Limit(stereo[n]);
 }
}
