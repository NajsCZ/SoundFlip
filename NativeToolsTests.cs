// SPDX-License-Identifier: MIT
using System;

// Synthetic 48 kHz buffers only. No device, Windows setting or file is used.
static class NativeToolsTests {
 static int passed;
 static void Check(bool success,string test){
  if(!success)throw new Exception("Native tools: "+test);
  passed++;
 }
 static float[] Level(int frames,float x){
  var data=new float[frames*2];
  for(int n=0;n<data.Length;n++)data[n]=x;
  return data;
 }
 static bool Silent(float[] data){
  foreach(float sample in data)if(sample!=0)return false;
  return true;
 }
 static void Gate(){
  var host=new VoiceGate();var guest=new VoiceGate();
  var data=new[]{-0.2f,0.6f,1.3f,-1.7f,float.NaN,float.PositiveInfinity};
  Check(host.Process(data,1,false)==0.6f,"raw input peak");
  Check(host.Process(data,3,false)==1&&data[3]==-1.7f&&float.IsNaN(data[4])&&float.IsInfinity(data[5]),"manual bypass preserves samples");
  host.Process(data,3,true);Check(Silent(data),"first lookahead frames");
  host.Reset();
  var low=Level(4800,0.005f);
  Check(host.Process(low,4800,true)==0.005f&&Silent(low),"below open threshold");
  var speech=Level(480,0.006f);
  host.Process(speech,480,true);
  Check(speech[480]==0.006f&&speech[959]==0.006f,"opening consonant preserved");
  var middle=Level(24000,0.003f);
  host.Process(middle,24000,true);
  Check(middle[47999]==0.003f,"hysteresis while talking");
  var idle=Level(480,0.003f);
  guest.Process(idle,480,true);Check(Silent(idle),"host does not open guest gate");
  var a=Level(480,0.13f);var b=Level(480,-0.16f);
  host.Process(a,480,true);guest.Process(b,480,true);
  Check(a[959]==0.13f&&b[959]==-0.16f,"two simultaneous speakers");
  var tail=Level(14400,0.001f);
  host.Process(tail,14400,true);
  Check(tail[9000*2]==0.001f&&tail[10500*2]>0&&tail[10500*2]<0.001f&&tail[24000]==0,"hold then fade to silence");
  guest.Reset();
  var after=Level(480,0.001f);
  guest.Process(after,480,true);Check(Silent(after),"no delayed speech after reset");
  guest.Process(Level(480,0.25f),480,true);
  var quiet=Level(480,0.002f);
  guest.Process(quiet,480,false);Check(quiet[0]==0.002f,"manual mode has no delay");
  guest.Process(quiet,480,true);Check(Silent(quiet),"manual mode clears lookahead");
  var invalid=Level(480,float.NaN);invalid[1]=float.PositiveInfinity;
  Check(guest.Process(invalid,480,true)==0&&Silent(invalid),"invalid inputs never open gate");
  var varied=Level(480,0.23f);
  varied[100]=-0.4f;varied[101]=0.5f;
  guest.Process(varied,400,true);
  Check(varied[580]==-0.4f&&varied[581]==0.5f&&varied[800]==0.23f,"stereo preserved and limited to requested range");
  host.Reset();guest.Reset();
  var continuous=Level(1920,0.1f);
  var packet=new float[2];
  host.Process(continuous,1920,true);
  bool same=true;
  for(int i=0;i<1920;i++){
   packet[0]=packet[1]=0.1f;
   guest.Process(packet,1,true);same&=packet[0]==continuous[2*i]&&packet[1]==continuous[2*i+1];
  }
  Check(same,"gate timing independent of capture packet sizes");
 }
 static void Probe(){
  float[] tone=BridgeProbe.MakeTone();
  float peak=0;foreach(float x in tone)peak=Math.Max(peak,Math.Abs(x));
  Check(tone.Length==3840&&tone[0]==0&&tone[tone.Length-1]==0&&peak>0.029f&&peak<=0.03f,"quiet sweep with smooth ends");
  var clip=new float[42240];const int baseline=2400;
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"no signal");
  var noise=new Random(152);
  foreach(int delay in new[]{2400,2881,3998,8735,19360,36000}){
   for(int i=0;i<clip.Length;i++)clip[i]=(float)((noise.NextDouble()-0.5)*0.0007);
   float scale=delay%2==0?0.12f:-0.8f;
   for(int i=0;i<tone.Length;i++)clip[delay+i]+=tone[i]*scale;
   Check(BridgeProbe.Matches(clip,clip.Length,baseline),"delayed, noisy return at frame "+delay);
  }
  Check(!BridgeProbe.Matches(clip,clip.Length-1,baseline),"incomplete quiet tail");
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline-1),"insufficient quiet baseline");
  clip[400]=float.NaN;
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"invalid input samples");
  Array.Clear(clip,0,clip.Length);
  Array.Copy(tone,0,clip,4000,tone.Length/2);
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"partial return");
  for(int n=0;n<tone.Length;n++)clip[4000+n]=tone[n]*0.01f;
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"faint bleed");
  Array.Copy(tone,0,clip,4000,tone.Length);Array.Copy(tone,0,clip,16000,tone.Length);
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"multiple echoes");
  for(int i=0;i<clip.Length;i++)clip[i]=(float)(0.01*Math.Sin(i*0.25));
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"unrelated tone");
  Array.Copy(tone,0,clip,4000,tone.Length);
  Check(!BridgeProbe.Matches(clip,clip.Length,baseline),"unrelated audio outside sweep");
  bool canceled=false;
  try{BridgeProbe.Check(null,()=>true);}catch(OperationCanceledException){canceled=true;}
  Check(canceled,"cancellation before opening any stream");
  bool rejected=false;
  try{BridgeProbe.Check(null,()=>false);}catch(InvalidOperationException){rejected=true;}
  Check(rejected,"missing bridge fails before device access");
 }
 public static int Run(){
  passed=0;Gate();Probe();return passed;
 }
}
