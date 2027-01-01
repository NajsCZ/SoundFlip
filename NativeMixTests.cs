// SPDX-License-Identifier: MIT
using System;

// Test real sample values, independent of Windows, drivers or sound devices.
static class NativeMixTests {
 static int passed;
 static void Check(bool success,string test){
  if(!success)throw new Exception("Native mixer: "+test);
  passed++;
 }
 static bool Near(float actual,float expected){return Math.Abs(actual-expected)<0.00002f;}
 static float[] Tone(int frames,float left,float right){
  float[] data=new float[frames*2];
  for(int n=0;n<frames;n++){data[2*n]=left;data[2*n+1]=right;}
  return data;
 }
 static bool Silent(float[] samples){
  foreach(float sample in samples)if(sample!=0)return false;
  return true;
 }
 static bool Valid(float[] samples){
  foreach(float sample in samples)if(float.IsNaN(sample)||Math.Abs(sample)>1)return false;
  return true;
 }
 static void Permutations(){
  const int frames=960;
  var first=Tone(frames,0.07f,0.13f);
  var second=Tone(frames,0.23f,0.17f);
  var pc=Tone(frames,0.08f,-0.05f);
  var data=Tone(frames,1,1);
  var mix=new NativeMix();
  int[,] levels={{100,100,100,100},{40,60,150,50},{0,100,25,130},{100,0,100,100},{95,80,0,75},{60,55,80,0},{105,-2,175,-10}};
  for(int flags=0;flags<128;flags++)for(int j=0;j<levels.GetLength(0);j++){
   bool on1=(flags&1)!=0,on2=(flags&2)!=0,m1=(flags&4)!=0,m2=(flags&8)!=0;
   bool talk=(flags&16)!=0,send=(flags&32)!=0,monitor=(flags&64)!=0;
   int v1=levels[j,0],v2=levels[j,1],g1=levels[j,2],g2=levels[j,3];
   mix.Clear();mix.Configure(on1,on2,m1,m2,talk,send,monitor,v1,v2,g1,g2);
   mix.Push(0,first,frames);mix.Push(1,second,frames);mix.Push(2,pc,frames);
   float a=on1&&m1?Math.Max(0,Math.Min(150,g1))/1000f:0;
   float b=on2&&m2?Math.Max(0,Math.Min(150,g2))/500f:0;
   float x=on1?Math.Max(0,Math.Min(100,v1))/100f:0;
   float y=on2?Math.Max(0,Math.Min(100,v2))/100f:0;
   float host=talk?x*b:0,guest=talk?y*a:0,chat=send?a+b:0;
   mix.Pull(2,data,frames);
   Check(Near(data[1900],chat)&&Near(data[1901],chat)&&(chat!=0||Silent(data)),"mic-only mono sum "+flags+"/"+j);
   mix.Pull(0,data,frames);
   Check(Near(data[1900],host)&&Near(data[1901],host)&&(host!=0||Silent(data)),"host hears only guest "+flags+"/"+j);
   mix.Pull(1,data,frames);
   Check(Near(data[1900],guest+(monitor?y*0.08f:0))&&Near(data[1901],guest-(monitor?y*0.05f:0)),"guest stereo and partner "+flags+"/"+j);
  }
 }
 static void ClearMuteAndReconnect(){
  var mix=new NativeMix();
  var data=Tone(960,0.2f,0.2f);
  var post=Tone(960,0,0);
  for(int mode=0;mode<5;mode++){
   mix.Configure(true,true,true,true,true,true,true,100,100);
   for(int i=0;i<3;i++)mix.Push(i,data,960);
   if(mode==0)mix.Clear();
   if(mode==1)mix.Configure(false,false,true,true,true,true,true,100,100);
   if(mode==2)mix.Configure(true,true,true,true,false,false,false,100,100);
   if(mode==3)mix.Configure(true,true,true,true,true,true,false,100,100,0,0);
   if(mode==4)mix.Configure(true,true,false,false,true,true,false,100,100);
   if(mode>0)for(int i=0;i<3;i++)mix.Push(i,data,960);
   mix.Configure(true,true,true,true,true,true,true,100,100);
   for(int i=0;i<3;i++){
    mix.Pull(i,post,960);Check(Silent(post),"no old audio after rearming "+mode+"/"+i);
   }
  }
  mix.Push(0,data,960);mix.Push(1,data,960);
  mix.Configure(true,true,false,true,true,true,true,100,100);
  mix.Pull(2,post,960);
  Check(Near(post[1900],0.2f),"mute only host while guest continues");
  mix.Pull(1,post,960);Check(Silent(post),"immediate local mute");
  mix.Pull(0,post,960);Check(Near(post[1900],0.2f),"guest monitor unaffected by host mute");
  mix.Push(1,data,960);mix.Configure(true,true,false,true,true,false,true,100,100);
  mix.Pull(2,post,960);Check(Silent(post),"voice muted without flushing local audio");
  mix.Pull(0,post,960);Check(Near(post[500],0.2f),"local talk still active");
 }
 static void ClocksAndBoundaries(){
  var mix=new NativeMix();
  var data=Tone(960,0.3f,-0.4f);
  var output=Tone(480,0,0);
  mix.Configure(true,true,true,true,true,true,true,100,100,150,150);
  foreach(int direction in new[]{-1,1}){
   mix.Clear();bool smooth=true;
   // 22 simulated seconds. Alternate capture packet sizes and deliberately
   // introduce a clock mismatch of roughly 2,083 parts per million.
   for(int tick=0;tick<2200;tick++){
    int frames=(tick%2==0?240:720)+direction;
    mix.Push(2,data,frames);mix.Pull(1,output,480);
    if(tick>2)for(int i=0;i<480;i++)
     if(!Near(output[2*i],0.3f)||!Near(output[2*i+1],-0.4f))smooth=false;
   }
   Check(smooth,"unequal device clocks "+direction);
  }
  for(int i=0;i<18;i++)mix.Pull(1,output,480);
  Check(Silent(output),"starved stream never loops old samples");
  mix.Push(2,data,240);mix.Pull(1,output,480);mix.Pull(1,output,480);
  Check(Near(output[800],0.3f),"short sound survives restart");
  mix.Clear();var big=Tone(9600,0.1f,0.1f);
  for(int n=4800*2;n<big.Length;n++)big[n]=-0.5f;
  mix.Push(0,big,9600);mix.Pull(2,output,480);
  Check(Near(output[0],-0.75f),"overflow retains newest audio");
  mix.Clear();var voice=Tone(960,1,1);
  mix.Push(0,voice,960);mix.Push(1,voice,960);
  mix.Pull(2,output,480);mix.Pull(2,output,480);
  Check(Valid(output)&&output[900]>0.8f&&output[900]<1,"simultaneous voice limiter");
  mix.Clear();var invalid=Tone(960,float.NaN,float.PositiveInfinity);
  for(int i=0;i<3;i++)mix.Push(i,invalid,960);
  for(int i=0;i<3;i++){mix.Pull(i,invalid,960);Check(Silent(invalid),"non-finite sample "+i);}
  mix.Clear();output[958]=0.6f;mix.Pull(1,output,479);
  Check(output[958]==0.6f,"render respects frame count");
  bool caught=false;
  try{mix.Push(2,data,961);}catch(ArgumentOutOfRangeException){caught=true;}
  Check(caught,"reject oversized capture");
 }
 public static int Run(){
  passed=0;Permutations();ClearMuteAndReconnect();ClocksAndBoundaries();return passed;
 }
}
