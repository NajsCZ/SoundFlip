// SPDX-License-Identifier: MIT
using System;

// Digital return control for endpoint mirroring only. The main render client
// receives mono guest speech, and loopback sees that same speech mixed into
// the PC audio. Work from *submitted* samples, after gain, drift compensation
// and limiting. No test tones, extra audio buffers in the path or saved audio.
internal sealed class ReturnFilter {
 const int Mask=16383,Reach=5760,Window=480; // search up to 120 ms at 48 kHz
 const double Floor=0.00000625; // about -52 dBFS
 readonly float[] history=new float[Mask+1],center=new float[Window];
 long written,next;
 int valid,tail,cooldown,page,gapTail;
 bool locked;
 float gain,release;

 static float Sample(float x){
  return float.IsNaN(x)||float.IsInfinity(x)?0:x>1?1:x< -1?-1:x;
 }
 static void Check(float[] stereo,int n){
  if(stereo==null)throw new ArgumentNullException("stereo");
  if(n<0||n>stereo.Length/2)throw new ArgumentOutOfRangeException("frames");
 }
 public void Clear(){
  Array.Clear(history,0,history.Length);Array.Clear(center,0,center.Length);
  written=next=0;valid=tail=cooldown=page=gapTail=0;locked=false;gain=release=0;
 }
 public void Gap(){
  // Drop clock alignment and any voice samples that precede the gap.
  // Keep the guard up while previously queued speech might still return.
  int guard=tail;Clear();tail=gapTail=guard;
 }
 public void Rendered(float[] stereo,int frames){
  Check(stereo,frames);
  double energy=0,peak=0;
  for(int i=0;i<frames;i++){
   float x=(Sample(stereo[2*i])+Sample(stereo[2*i+1]))*.5f;
   history[(int)written&Mask]=x;written++;
   energy+=x*x;peak=Math.Max(peak,Math.Abs(x));
  }
  if(energy>frames*Floor||peak>.012)tail=Reach+Math.Min(frames,Window);
 }

 // Positive normalized correlation of the loopback center with an aligned
 // render history. Score sparse candidates first, then verify every sample.
 double Score(long pos,int stride,out double slope){
  double xx=0,xy=0,yy=0;
  for(int i=0;i<valid;i+=stride){
   double x=history[((int)pos+i)&Mask],y=center[i];
   xx+=x*x;yy+=y*y;xy+=x*y;
  }
  slope=0;
  if(xx<Floor*valid/stride*.25||yy<=0||xy<=0)return 0;
  slope=xy/xx;
  return slope<.01||slope>2?0:xy*xy/(xx*yy);
 }
 bool Locate(out long pos,out double score,out double slope){
  pos=0;score=slope=0;
  if(valid<96||written==0||cooldown>0)return false;
  int stride=Math.Max(1,valid/36);
  long last=written-valid;
  const int width=Reach/4;
  if(page*width>=(written-1))page=0;
  last-=page*width;
  long first=Math.Max(1-valid,last-width);
  if(last<first)return false;
  // Search only on acquisition or loss. The loopback and render clocks
  // belong to the same endpoint, so a lock usually lasts the whole call.
  // Spread the 120 ms horizon over four passes. Even an unrelated input
  // cannot cause a large correlation scan on a short audio service cycle.
  page=(page+1)%4;cooldown=960;
  double best=0;
  for(long j=last;j>=first;j--){
   double g,s=Score(j,stride,out g);
   if(s>best){best=s;pos=j;if(s>.9999999)break;}
  }
  if(best<.25)return false;
  score=Score(pos,1,out slope);
  if(score<=.62)return false;
  page=0;return true;
 }

 public void Filter(float[] stereo,int frames){
  Check(stereo,frames);
  for(int i=0;i<frames;i+=Window)
   Block(stereo,i*2,Math.Min(Window,frames-i));
 }
 // A noisy mic can be active while music masks its return. A failed
 // correlation alone is not evidence that the whole center is echo.
 // Bound the return by the largest recently submitted sample with the
 // same 2x gain ceiling used in Score(). Preserve the full guard for a
 // possible isolated voice or a gap that discarded our reference.
 float Guard(int n){
  if(gapTail>0)return 1;
  float pc=0,voice=0;
  for(int i=valid-n;i<valid;i++)pc=Math.Max(pc,Math.Abs(center[i]));
  if(pc==0)return 1;
  int end=(int)written,span=(int)Math.Min(written,Reach+Window);
  for(int i=1;i<=span;i++){
   float x=Math.Abs(history[(end-i)&Mask]);
   if(x>voice)voice=x;
   if(2*voice>=pc)return 1;
  }
  float ratio=2*voice/pc;
  return ratio*ratio;
 }
 void Block(float[] data,int at,int n){
  cooldown=Math.Max(0,cooldown-n);
  if(tail==0&&release==0){
   if(locked)next+=n;
   valid=0;return;
  }
  // Aggregate short/split packets for matching, but emit each immediately.
  int keep=Math.Min(valid,Window-n);
  if(keep!=0)Array.Copy(center,valid-keep,center,0,keep);
  valid=keep+n;
  for(int i=0;i<n;i++)
   center[keep+i]=(Sample(data[at+2*i])+Sample(data[at+2*i+1]))*.5f;

  long pos=next-keep;
  bool predict=locked&&pos>=written-Reach-valid&&pos+valid<=written;
  double slope=0,quality=predict?Score(pos,1,out slope):0;
  bool match=predict&&quality>.090;
  bool quiet=false;
  if(predict&&!match){
   double energy=0;
   for(int i=0;i<n;i++){
    double x=history[((int)next+i)&Mask];energy+=x*x;
   }
   quiet=energy<Floor*n*.25;
  }
  if(!match&&!quiet){
   long candidate;double q,s;
   if(Locate(out candidate,out q,out s)){
    pos=candidate;quality=q;slope=s;match=true;
    if(!predict||pos+keep!=next)gain=0;
   }
  }
  float balance=0;
  if(match){
   locked=true;next=pos+valid;
   // For clean copies the least-squares coefficient is exact. Smooth
   // noisier estimates so unrelated stereo content does not modulate speech.
   if(gain==0||quality>.995)gain=(float)slope;
   else gain+=(float)((slope-gain)*(quality>.8?.24:.08));
   // Normally the render is centered. Change the stereo difference only
   // when it is itself a demonstrably coherent copy of the return.
   if(n>=48){
    double xx=0,xy=0,yy=0;
    for(int i=0;i<n;i++){
     double x=history[((int)pos+keep+i)&Mask],y=(data[at+i*2]-data[at+i*2+1])*.5;
     xx+=x*x;xy+=x*y;yy+=y*y;
    }
    if(xx>Floor*n*.25&&xy*xy>.90*xx*yy)
     balance=(float)Math.Max(-gain,Math.Min(gain,xy/xx));
   }
  }else if(predict)next+=n;
  else locked=false;
  float guard=tail>0&&!match&&!quiet?Guard(n):0;
  if(guard>release)release=guard;
  for(int i=0;i<n;i++){
   int k=at+i*2;
   float l=Sample(data[k]),r=Sample(data[k+1]);
   if(match&&(l!=0||r!=0)){
    float x=history[((int)pos+keep+i)&Mask];
    // Do not synthesize stored speech into a quiet or unrelated sample
    // when an input changes in the middle of a packet.
    float limit=Math.Max(Math.Abs(l),Math.Abs(r))*2;
    l-=Math.Min(limit,Math.Max(-limit,(gain+balance)*x));
    r-=Math.Min(limit,Math.Max(-limit,(gain-balance)*x));
   }
   if(release>0){
    // Reduce only the common component. Partner speech is added later.
    float mid=(l+r)*.5f*release;
    l-=mid;r-=mid;
    if(release>guard)release=Math.Max(guard,release-1f/144);
   }
   data[k]=Sample(l);data[k+1]=Sample(r);
  }
  tail=Math.Max(0,tail-n);
  gapTail=Math.Max(0,gapTail-n);
 }
}
