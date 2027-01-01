// SPDX-License-Identifier: MIT
using System;

static class ReturnFilterTests {
 static int count;
 static void Check(bool good,string name){
  if(!good)throw new Exception("Return control: "+name);
  count++;
 }
 static float[] Reference(int n){
  var rng=new Random(3991);
  float[] voice=new float[n];
  double last=0;
  for(int i=0;i<n;i++){
   last=.82*last+.165*(rng.NextDouble()-.5);
   voice[i]=(float)(last+.09*Math.Sin(i*.028)+.08*Math.Cos(i*.071));
  }
  return voice;
 }
 static void Copy(int delay,float level,int packet,bool pc,bool drift){
  var f=new ReturnFilter();
  var voice=Reference(48000);
  var render=new float[packet*2];
  var loop=new float[packet*2];
  double original=0,residual=0,other=0,side=0;
  int p=0;
  for(;p+packet<=voice.Length;p+=packet){
   if(drift&&p==24000){f.Gap();delay+=191;}
   for(int i=0;i<packet;i++){
    int t=p+i;
    render[2*i]=render[2*i+1]=voice[t];
    float x=t<delay?0:voice[t-delay]*level;
    float l=pc?(float)Math.Sin(t*.14)*.046f:0;
    float r=pc?(float)Math.Sin(t*.086)*.039f:0;
    loop[2*i]=x+l;loop[2*i+1]=x+r;
   }
   f.Rendered(render,packet);
   f.Filter(loop,packet);
   for(int i=0;i<packet;i++){
    int t=p+i;
    if(t<delay+2400||(drift&&t>=24000&&t<24000+delay+2400))continue;
    float x=voice[t-delay]*level;
    float l=pc?(float)Math.Sin(t*.14)*.046f:0;
    float r=pc?(float)Math.Sin(t*.086)*.039f:0;
    double a=loop[2*i]-l,b=loop[2*i+1]-r;
    original+=2*x*x;other+=l*l+r*r;
    residual+=a*a+b*b;side+=(a-b)*(a-b);
   }
  }
  string label=delay+"/"+packet+"/"+level;
  Check(original>0&&residual<original*(pc?.023:1e-8),"voice rejection "+label+" residual "+residual/original);
  if(pc){
   Check(residual<other*.3,"PC signal preserved "+label+" residual "+residual/other);
   Check(side<1e-6*other,"stereo image "+label);
  }
  f.Clear();
 }
 static void Asynchronous(){
  var f=new ReturnFilter();
  var voice=Reference(100000);
  var rng=new Random(67);
  var data=new float[1920];
  int submitted=0,captured=0;
  double residual=0,original=0;
  while(captured<96000){
   // The renderer runs ahead, its packet boundaries and the loopback
   // boundaries vary independently, and Windows applies a channel balance.
   int n=rng.Next(60,940);
   while(submitted<captured+n+240){
    int block=rng.Next(80,480);
    for(int i=0;i<block;i++)
     data[2*i]=data[2*i+1]=voice[submitted++];
    f.Rendered(data,block);
   }
   for(int i=0;i<n;i++){
    float x=voice[captured+i];
    data[2*i]=x;data[2*i+1]=x*.5f;
   }
   f.Filter(data,n);
   if(captured>=4800){
    for(int i=0;i<n;i++){
     original+=voice[captured+i]*voice[captured+i];
     residual+=data[2*i]*data[2*i]+data[2*i+1]*data[2*i+1];
    }
   }
   captured+=n;
  }
  Check(residual<original*.001,"independent packets and channel balance "+residual/original);
  Array.Clear(data,0,data.Length);f.Filter(data,480);
  Check(Array.TrueForAll(data,v=>v==0),"no anti-voice on silent input");
 }
 static void Safety(){
  var f=new ReturnFilter();
  var y=new float[960];
  var small=new float[960];
  for(int i=0;i<960;i++){y[i]=(i%2==0?.33f:.15f);small[i]=.001f;}
  for(int j=0;j<20;j++){f.Rendered(small,480);f.Filter(y,480);}
  Check(y[0]==.33f&&y[959]==.15f,"do not duck quiet noise");
  var full=new float[960];
  for(int i=0;i<960;i++)full[i]=.3f;
  f.Rendered(full,480);
  f.Gap();
  f.Filter(y,480);
  Check(Math.Abs(y[0]+y[1])<1e-6&&Math.Abs(y[0]-y[1]-.18f)<1e-6,"gap preserves side only");
  Array.Clear(y,0,y.Length);
  for(int j=0;j<20;j++){f.Rendered(small,480);f.Filter(y,480);}
  Check(Array.TrueForAll(y,v=>v==0),"no return into silence");
  y[0]=.33f;f.Filter(y,480);
  Check(y[0]==.33f,"guard releases after tail");
  f.Rendered(full,480);f.Clear();f.Filter(y,480);
  Check(y[0]==.33f,"no reuse after reset");
  bool caught=false;
  try{f.Filter(y,481);}catch(ArgumentOutOfRangeException){caught=true;}
  Check(caught,"buffer bounds");
 }
 // G935 at 150% mic gain, 33% partner volume, 34% guest volume. A 380 ms
 // burst used to erase 500 ms of mono program audio while matching failed.
 static void MaskedReturn(int mode){
  var f=new ReturnFilter();
  var render=new float[960];var loop=new float[960];var guest=new float[48000];
  var rng=new Random(40);
  double expected=0,actual=0,error=0;
  int silent=0;
  for(int p=0;p<48000;p+=480){
   for(int i=0;i<480;i++){
    int t=p+i;
    double amplitude=mode==0?.02:mode==1?.08:.37;
    guest[t]=t>=9600&&t<27840?(float)((rng.NextDouble()*2-1)*amplitude*1.50*.33):0;
    render[2*i]=render[2*i+1]=guest[t];
    float pc=mode==2?0:(float)(.14*Math.Sin(t*.031)+.063*Math.Sin(t*.095));
    float echo=t<1377||mode==0?0:guest[t-1377];
    loop[2*i]=loop[2*i+1]=pc+echo;
   }
   f.Rendered(render,480);f.Filter(loop,480);
   if(p<9600||p>=33600)continue;
   double block=0;
   for(int i=0;i<480;i++){
    int t=p+i;
    double clean=mode==2?0:(.14*Math.Sin(t*.031)+.063*Math.Sin(t*.095))*.34;
    double heard=loop[2*i]*.34;
    block+=heard*heard;
    expected+=clean*clean;actual+=heard*heard;error+=(heard-clean)*(heard-clean);
   }
   if(block<.000001)silent++;
  }
  if(mode==2)Check(actual<1e-8,"isolated delayed return suppressed during burst");
  else{
   Check(silent==0,"no missing PC blocks under guest mic noise");
   Check(actual>expected*(mode==0?.93:.67),"retain dominant mono program");
   Check(error<expected*(mode==0?.001:.08),"masking fallback tracks original program");
  }
 }
 public static int Run(){
  count=0;Safety();Asynchronous();
  for(int i=0;i<3;i++)MaskedReturn(i);
  foreach(int delay in new[]{0,61,480,955,1440,2921,5100})
   foreach(float level in new[]{.22f,.8f,1f})Copy(delay,level,480,false,false);
  foreach(int packet in new[]{64,128,240,480,960})
   Copy(1377,1f,packet,true,true);
  Copy(799,.55f,480,true,false);
  return count;
 }
}
