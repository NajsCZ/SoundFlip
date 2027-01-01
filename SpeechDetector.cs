// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;

// Local, independent detector on each already-open microphone. It only
// controls the app mix. No samples are changed, sent or written to disk.
// All scratch space is allocated before the first capture packet.
sealed class SpeechWindow {
 const int Length=480,Hop=120,N=512,Bins=171;
 const int Taps=31;
 static readonly double[] lowpass=new double[Taps],window=new double[Length];
 static readonly double[] twiddleR=new double[N/2],twiddleI=new double[N/2];
 static readonly int[] reversal=new int[N];
 readonly double[] delays=new double[Taps],recent=new double[Length],pitch=new double[Length];
 readonly double[] real=new double[N],imag=new double[N];
 readonly double[] power=new double[Bins],previous=new double[Bins];
 readonly double[] envelope=new double[10];
 int envIndex;bool firstWindow=true;
 int head,phase,position,available,hop,hits,misses;
 double x1,x2,y1,y2,background;
 long until,last;
 static SpeechWindow(){
  // Anti-alias filter before decimation from 48 to 12 kHz.
  double sum=0;
  for(int i=0;i<Taps;i++){
   int k=i-Taps/2;
   double sinc=k==0?.2:Math.Sin(Math.PI*.2*k)/(Math.PI*k);
   lowpass[i]=sinc*(.54-.46*Math.Cos(2*Math.PI*i/(Taps-1)));sum+=lowpass[i];
  }
  for(int i=0;i<Taps;i++)lowpass[i]/=sum;
  for(int i=0;i<Length;i++)window[i]=.5-.5*Math.Cos(2*Math.PI*i/(Length-1));
  for(int i=0;i<N/2;i++){
   twiddleR[i]=Math.Cos(2*Math.PI*i/N);twiddleI[i]=-Math.Sin(2*Math.PI*i/N);
  }
  for(int i=0;i<N;i++){
   int j=0;for(int mask=1;mask<N;mask<<=1)j=j*2+((i&mask)==0?0:1);
   reversal[i]=j;
  }
 }
 public void Reset(){
  head=phase=position=available=hop=hits=misses=0;
  x1=x2=y1=y2=background=0;until=last=0;
  Array.Clear(envelope,0,envelope.Length);envIndex=0;firstWindow=true;
  Array.Clear(delays,0,Taps);Array.Clear(recent,0,Length);Array.Clear(pitch,0,Length);
  Array.Clear(previous,0,Bins);Array.Clear(power,0,Bins);
  Array.Clear(real,0,N);Array.Clear(imag,0,N);
 }
 public bool Active(long now){return until!=0&&now>=last&&now<until;}
 public void Feed(float[] data,int frames,long now){
  if(last!=0&&(now<last||now-last>Stopwatch.Frequency/10))Reset();
  last=now;
  for(int i=0;i<frames*2;i+=2){
   double input=.5*(data[i]+data[i+1]);
   delays[head]=input>=-1&&input<=1?input:0;
   if(++head==Taps)head=0;
   if(++phase!=4)continue;
   phase=0;
   double x=0;int pos=head;
   for(int k=0;k<Taps;k++){
    x+=lowpass[k]*delays[pos];if(++pos==Taps)pos=0;
   }
   // High-pass biquad at 120 Hz limits desk rumble and breath blasts.
   double y=.95654323*(x-2*x1+x2)+1.91119707*y1-.91497583*y2;
   x2=x1;x1=x;y2=y1;y1=y;
   recent[position]=y;
   if(++position==Length)position=0;
   if(available<Length)available++;
   if(++hop==Hop){hop=0;if(available==Length)Analyse(now);}
  }
 }
 // Return true for a voiced frame with a repeated glottal period.
 // Reject impulse trains that have little energy in one of the two spans.
 bool Periodic(bool open){
  double best=0;
  for(int lag=29;lag<=166;lag++){
   double cross=0,energy=0;
   for(int i=lag;i<Length;i+=2){
    double a=pitch[i],b=pitch[i-lag];
    cross+=a*b;energy+=a*a+b*b;
   }
   if(energy>1e-14)best=Math.Max(best,2*cross/energy);
  }
  return best>(open?.44:.56);
 }
 void Transform(){
  for(int len=2;len<=N;len*=2){
   int half=len/2,step=N/len;
   for(int offset=0;offset<N;offset+=len){
    for(int j=0,k=0;j<half;j++,k+=step){
     int a=offset+j,b=a+half;
     double u=twiddleR[k]*real[b]-twiddleI[k]*imag[b];
     double v=twiddleR[k]*imag[b]+twiddleI[k]*real[b];
     real[b]=real[a]-u;imag[b]=imag[a]-v;real[a]+=u;imag[a]+=v;
    }
   }
  }
 }
 bool Voiced(bool open,out double motion){
  motion=0;
  int p=position;double prev=0,total=0;
  Array.Clear(imag,0,N);
  for(int k=0;k<Length;k++){
   double x=recent[p];if(++p==Length)p=0;
   pitch[k]=x-.65*prev;prev=x;
   real[reversal[k]]=x*window[k];
  }
  for(int k=Length;k<N;k++)real[reversal[k]]=0;
  Transform();
  double mid=0,low=0,high=0,peak=0;
  for(int k=0;k<Bins;k++){
   double a=real[k]*real[k]+imag[k]*imag[k];
   power[k]=a;total+=a;
   if(k>=8&&k<48)low+=a;
   if(k>=24&&k<147)mid+=a;
   if(k>=48)high+=a;
   if(k>=4)peak=Math.Max(peak,a);
  }
  // Reject bass-only noises, narrow whistles, fans and broadband hiss.
  if(total<1e-10||low<.08*total||mid<.024*total||high<.0015*total||peak<.039*total)return false;
  int peaks=0,upperPeaks=0;double strongest=0;
  for(int k=4;k<Bins-2;k++){
   if(power[k]<.0015*total||power[k]<=power[k-1]||power[k]<power[k+1])continue;
   peaks++;
   // Above ~700 Hz, screen for a dominant whine or the dense
   // pattern of sustained upper harmonics common in motor noise.
   double group=power[k-1]+power[k]+power[k+1];
   if(k>=30){
    if(group>.72*total)return false;
    if(power[k]>=.004*total)upperPeaks++;
   }
   strongest=Math.Max(strongest,group);
  }
  if(peaks<3||strongest>.925*total||upperPeaks>=6||!Periodic(open))return false;
  // A fixed pitched machine can have several harmonics. Require changes
  // in the *relative* spectrum too. Volume changes alone do not count.
  for(int k=4;k<Bins;k++){
   double part=power[k]/total;
   motion+=Math.Abs(part-previous[k]);
   if(hits==0)previous[k]=part;
  }
  return true;
 }
 void Analyse(long now){
  // A single key strike can contaminate four overlapping windows. Look
  // for sustained energy in *each* non-overlapping 10 ms slice too.
  double ms=0,lo=double.MaxValue,hi=0,first=0,tail=0;
  int p=position;
  for(int j=0;j<Length;j+=Hop){
   double e=0;
   for(int k=0;k<Hop;k++){
    e+=recent[p]*recent[p];if(++p==Length)p=0;
   }
   // Save energy from the newest 10 ms only, except on initial fill.
   if(firstWindow||j==Length-Hop){
    envelope[envIndex]=e/Hop;
    if(++envIndex==envelope.Length)envIndex=0;
   }
   if(j==0)first=e;
   if(j==Length-Hop)tail=e;
   lo=Math.Min(lo,e);hi=Math.Max(hi,e);ms+=e;
  }
  ms/=Length;
  firstWindow=false;
  // A hollow knock can have a periodic tail. Only start ducking if
  // energy has held up against the loudest slice of the last 100 ms.
  // Once speaking, softer syllables can keep the existing hold active.
  double recentPeak=0;
  for(int j=0;j<envelope.Length;j++)recentPeak=Math.Max(recentPeak,envelope[j]);
  bool open=Active(now);
  double min=open?.000016:.000055;
  double motion;
  // Exclude isolated transients and their rapidly decaying reflections.
  bool sustained=lo>=hi*.065&&tail>=first*.51;
  if(sustained&&ms>Math.Max(min,background*(open?1.6:2.4))&&Voiced(open,out motion)){
   misses=0;
   if(hits<10)hits++;
   if(hits>=4&&motion>.105&&(open||ms>=recentPeak*0.4)){
    until=now+Stopwatch.Frequency*440L/1000;
    for(int k=4;k<Bins;k++)previous[k]=0;
    hits=0;
   }
  }else{
   if(misses<2)misses++;
   if(misses>=2)hits=0;
   // Slow rise and fast fall. Ignore a brief click when estimating noise.
   if(!open)background+=(Math.Min(ms,.0004)-background)*(ms<background?.13:.008);
  }
 }
}
