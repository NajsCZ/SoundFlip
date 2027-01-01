// SPDX-License-Identifier: MIT
using System;
using System.Runtime.InteropServices;

// Render loopback is captured in the device mix format. Decode on the worker
// into the mixer's 48 kHz float stereo format. All storage is allocated before
// Start. Native packet sizes and frame counts below are in the endpoint rate.
internal sealed class MirrorFormat {
 const int Target=48000;
 static readonly Guid Pcm=new Guid("00000001-0000-0010-8000-00AA00389B71");
 static readonly Guid Float=new Guid("00000003-0000-0010-8000-00AA00389B71");
 readonly int rate,channels,bytes,block,shift;
 readonly bool floating;
 readonly float[] left,right;
 byte[] raw;
 int taps,phases,head,phase;
 float[] filters,history;

 static int Word(IntPtr p,int offset){return (ushort)Marshal.ReadInt16(p,offset);}
 static Exception Unsupported(){
  return new InvalidOperationException("Unsupported main headset format. Try stereo at 48 kHz in Windows Sound settings.");
 }
 internal MirrorFormat(IntPtr wave){
  if(wave==IntPtr.Zero)throw Unsupported();
  int tag=Word(wave,0),bits=Word(wave,14),valid=bits,mask=0;
  rate=Marshal.ReadInt32(wave,4);channels=Word(wave,2);block=Word(wave,12);bytes=bits/8;
  if(tag==0xFFFE){
   if(Word(wave,16)<22)throw Unsupported();
   valid=Word(wave,18);if(valid==0)valid=bits;
   mask=Marshal.ReadInt32(wave,20);
   Guid subtype=(Guid)Marshal.PtrToStructure(IntPtr.Add(wave,24),typeof(Guid));
   tag=subtype==Float?3:subtype==Pcm?1:0;
  }
  floating=tag==3;
  if(rate<8000||rate>384000||channels<1||channels>18||bits%8!=0||
     block!=channels*bytes||Marshal.ReadInt32(wave,8)!=rate*block||
     valid<1||valid>bits||(!floating&&(tag!=1||bytes>4))||
     (floating&&(valid!=bits||(bytes!=4&&bytes!=8))))throw Unsupported();
  // Valid integer bits occupy the high end of each little-endian container.
  shift=32-valid;
  left=new float[channels];right=new float[channels];
  Matrix(mask);
 }

 void Matrix(int mask){
  if(mask==0){
   // Default channel order for plain WAVEFORMATEX and unspecified layouts.
   int[] defaults={0,4,3,7,0x33,0x37,0x3F,0x70F,0x63F};
   if(channels>=defaults.Length)throw Unsupported();
   mask=defaults[channels];
  }
  int i=0;
  double l=0,r=0;
  // WAVEFORMATEXTENSIBLE orders channels by increasing set bit. Preserve
  // left/right direction for both side and rear speakers on 7.1 headsets.
  for(int bit=1;bit<=0x20000;bit<<=1){
   if((mask&bit)==0)continue;
   if(i>=channels)throw Unsupported();
   switch(bit){
    case 1:left[i]=1;break;
    case 2:right[i]=1;break;
    case 4:left[i]=right[i]=0.70710678f;break;
    case 8:left[i]=right[i]=0.25f;break;
    case 0x10:case 0x40:case 0x200:case 0x1000:case 0x8000:left[i]=0.5f;break;
    case 0x20:case 0x80:case 0x400:case 0x4000:case 0x20000:right[i]=0.5f;break;
    default:left[i]=right[i]=0.5f;break;
   }
   l+=left[i]*left[i];r+=right[i]*right[i];i++;
  }
  if(i!=channels||(mask&~0x3FFFF)!=0)throw Unsupported();
  if(channels==1){left[0]=right[0]=1;return;}
  float gain=(float)(1.0/Math.Sqrt(Math.Max(1,Math.Max(l,r))));
  for(int k=0;k<channels;k++){left[k]*=gain;right[k]*=gain;}
 }

 internal int Prepare(int maxFrames){
  if(maxFrames<1||maxFrames>480000)throw Unsupported();
  raw=new byte[block*maxFrames];
  if(rate!=Target)BuildFilter();
  return (int)(((long)maxFrames*Target+rate-1)/rate);
 }
 void BuildFilter(){
  // Polyphase, Blackman-windowed sinc. Keep a consistent transition band
  // as the input rate increases. The 48 kHz path needs no filtering.
  int a=Target,b=rate;
  while(b!=0){int remainder=a%b;a=b;b=remainder;}
  phases=Math.Min(512,Target/a);
  taps=64*((rate+Target-1)/Target);
  filters=new float[taps*phases];history=new float[taps*2];
  double cutoff=0.92*Math.Min(1,Target/(double)rate);
  for(int p=0;p<phases;p++){
   double sum=0;
   for(int k=0;k<taps;k++){
    double x=k-taps/2+p/(double)phases;
    double angle=2*Math.PI*x/taps;
    double window=0.42+0.5*Math.Cos(angle)+0.08*Math.Cos(2*angle);
    double weight=window*(x==0?cutoff:Math.Sin(Math.PI*x*cutoff)/(Math.PI*x));
    filters[p*taps+k]=(float)weight;sum+=weight;
   }
   for(int k=0;k<taps;k++)filters[p*taps+k]/=(float)sum;
  }
 }
 internal void ResetHistory(){
  phase=head=0;
  if(history!=null)Array.Clear(history,0,history.Length);
 }
 internal void Clear(){
  ResetHistory();
  if(raw!=null)Array.Clear(raw,0,raw.Length);
 }
 internal void CopyPacket(IntPtr data,uint frames,bool silent){
  if(raw==null||frames>raw.Length/block)throw new InvalidOperationException("Invalid main headset packet size.");
  if(silent||frames==0)return;
  if(data==IntPtr.Zero)throw new InvalidOperationException("Missing main headset audio.");
  Marshal.Copy(data,raw,0,(int)frames*block);
 }
 static float Clip(float v){
  return float.IsNaN(v)||float.IsInfinity(v)?0:v>1?1:v< -1?-1:v;
 }
 float Sample(int at){
  if(floating)return Clip(bytes==4?BitConverter.ToSingle(raw,at):(float)BitConverter.ToDouble(raw,at));
  int x;
  switch(bytes){
   case 1:x=(raw[at]-128)<<24;break; // 8-bit PCM is unsigned.
   case 2:x=raw[at]<<16|raw[at+1]<<24;break;
   case 3:x=raw[at]<<8|raw[at+1]<<16|raw[at+2]<<24;break;
   default:x=raw[at]|raw[at+1]<<8|raw[at+2]<<16|raw[at+3]<<24;break;
  }
  return ((x>>shift)<<shift)*(1f/2147483648f);
 }
 internal int ConvertPacket(float[] stereo,int frames,bool silent){
  if(raw==null||frames<0||frames>raw.Length/block)throw new ArgumentOutOfRangeException("frames");
  long span=(long)frames*Target-phase;
  int count=span<=0?0:(int)((span+rate-1)/rate);
  if(stereo==null||stereo.Length/2<count)throw new ArgumentException("Insufficient stereo space.");
  if(silent){
   // A silent packet may have no native data pointer. Advance the clock
   // without leaking preceding samples through the resampling filter.
   Array.Clear(stereo,0,count*2);
   if(history!=null)Array.Clear(history,0,history.Length);
   phase=(int)((long)count*rate-span);
   return count;
  }
  int pos=0,at=0;
  for(int f=0;f<frames;f++){
   float l=0,r=0;
   for(int c=0;c<channels;c++,at+=bytes){
    float s=Sample(at);l+=s*left[c];r+=s*right[c];
   }
   if(rate==Target){stereo[pos++]=Clip(l);stereo[pos++]=Clip(r);continue;}
   if(head==0)head=taps*2;
   head-=2;history[head]=l;history[head+1]=r;
   // Integer time in units of 1/48000 of a source frame. Carry both the
   // exact remainder and filter history across all packet boundaries.
   while(phase<Target){
    int start=(phase*phases/Target)*taps,index=head;
    float x=0,y=0;
    for(int k=0;k<taps;k++){
     float coeff=filters[start+k];
     x+=history[index]*coeff;y+=history[index+1]*coeff;
     index+=2;if(index==history.Length)index=0;
    }
    stereo[pos++]=Clip(x);stereo[pos++]=Clip(y);
    phase+=rate;
   }
   phase-=Target;
  }
  return pos/2;
 }
}
