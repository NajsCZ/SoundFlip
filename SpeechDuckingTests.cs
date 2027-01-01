// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

static class SpeechDuckingTests {
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception("Ducking: "+name);count++;}
 static bool Near(float a,float b){return Math.Abs(a-b)<0.00002f;}
 sealed class Target:IAppGain {
  public string Id {get;private set;}
  public bool Active {get;set;}
  public volatile float Value;
  public int Writes,Failures;
  public bool Released;
  public Target(string id,float volume){Id=id;Value=volume;Active=true;}
  public void Write(float volume){
   if(Released)throw new Exception("released handle");
   if(Failures>0){Failures--;throw new InvalidOperationException();}
   Writes++;Value=volume;
  }
  public float Read(){if(Released)throw new Exception("double read");return Value;}
  public void Dispose(){Released=true;}
 }
 static void Speakers(){
  Check(ProcessAudio.CanLower(1,0,13,16,1),"normal third-party session");
  Check(!ProcessAudio.CanLower(1,0,16,16,1),"own local conversation");
  Check(!ProcessAudio.CanLower(1,0,0,16,1),"empty owner");
  Check(!ProcessAudio.CanLower(1,0,13,16,0),"system audio");
  Check(!ProcessAudio.CanLower(1,1,13,16,1),"multi-process");
  Check(!ProcessAudio.CanLower(0,0,13,16,1),"inactive");
 }
 // A synthetic voiced vowel with changing pitch, no recordings required.
 internal static float Vowel(int sample,double hz){
  double t=sample/48000.0;
  double phase=2*Math.PI*hz*(t+.38*t*t);
  return (float)(.041*Math.Sin(phase)+.032*Math.Sin(phase*2)+
   .052*Math.Sin(phase*3)+.025*Math.Sin(phase*5)+.013*Math.Sin(phase*9)+.009*Math.Sin(phase*14));
 }
 static void Sensor(){
  var s=new SpeechWindow();var data=new float[960];
  long second=Stopwatch.Frequency,t=second;
  var random=new Random(771);
  foreach(string sound in new[]{"silence","hum","tone","hiss","taps","DC","invalid","fixed motor"}){
   s.Reset();bool triggered=false;
   for(int k=0;k<125;k++){
    for(int n=0;n<480;n++){
     int i=k*480+n;
     double phase=2*Math.PI*i/48000;
     double x=0;
     if(sound=="hum")x=.3*Math.Sin(phase*60);
     if(sound=="tone")x=.1*Math.Sin(phase*820);
     if(sound=="hiss")x=.2*(random.NextDouble()-.5);
     if(sound=="taps")x=.6*Math.Exp(-(i%6000)/115.0)*Math.Sin(phase*950);
     if(sound=="DC")x=.2;
     if(sound=="invalid")x=double.NaN;
     if(sound=="fixed motor")x=.06*(Math.Sin(phase*250)+Math.Sin(phase*750)+Math.Sin(phase*1250));
     data[n*2]=data[n*2+1]=(float)x;
    }
    t+=second/100;s.Feed(data,480,t);triggered|=s.Active(t);
   }
   Check(!triggered,"ignore "+sound);
  }
  foreach(int hz in new[]{90,130,225,320}){
   s.Reset();
   for(int k=0;k<16;k++){
    for(int n=0;n<480;n++)data[2*n]=data[2*n+1]=Vowel(k*480+n,hz);
    t+=second/100;
    if(k%2==0){
     var tail=new float[2*307];Array.Copy(data,346,tail,0,tail.Length);
     s.Feed(data,173,t);s.Feed(tail,307,t);
    }else s.Feed(data,480,t);
    if(k==1)Check(!s.Active(t),"twenty ms too short");
    Check(data[958]==Vowel(k*480+479,hz),"samples unchanged");
   }
   Check(s.Active(t)&&s.Active(t+second/4),"voiced speech and short pause "+hz);
   Check(!s.Active(t+second/2),"no data expires");
   s.Feed(data,480,t+second/5);t+=second/5;
   Check(!s.Active(t),"no carryover across missing packets");
   s.Reset();Check(!s.Active(t),"mute reset");
  }
 }
 static void Volume(){
  var a=new Target("one",.8f);var b=new Target("two",.25f);var silent=new Target("silent",0);
  var duplicate=new Target("one",.45f);var other=new Target("new",.45f);
  int scans=0,errors=0;
  using(var bank=new DuckBank(()=>++scans==1?new List<IAppGain>{a,b,silent}:new List<IAppGain>{duplicate,other},error=>errors++)){
   bank.Tick(0,0);Check(scans==0,"no volume enumeration in silence");
   bank.Tick(10,30);bank.Tick(50,30);
   Check(Near(a.Value,.68f)&&Near(b.Value,.2125f),"smooth proportional attack");
   bank.Tick(90,30);bank.Tick(190,30);
   Check(Near(a.Value,.56f)&&Near(b.Value,.175f)&&silent.Writes==0,"30 percent reduction once");
   bank.Tick(620,30);
   Check(Near(a.Value,.56f)&&Near(other.Value,.315f)&&duplicate.Released&&duplicate.Writes==0,"new session and unchanged baseline");
   b.Value=.35f;bank.Tick(650,70);bank.Tick(730,70);
   Check(Near(a.Value,.24f)&&Near(b.Value,.35f),"preserve manual change");
   bank.Tick(800,0);bank.Tick(960,0);
   Check(Near(a.Value,.52f),"smooth recovery");
   bank.Tick(1120,0);
   Check(Near(a.Value,.8f)&&Near(b.Value,.35f)&&Near(other.Value,.45f)&&bank.Count==0&&errors==0,"restore individual levels");
  }
  Check(a.Released&&b.Released&&other.Released&&silent.Released,"release all sessions");
  for(int n=0;n<=100;n++){
   var v=new Target("x",.61f);
   using(var bank=new DuckBank(()=>new List<IAppGain>{v},error=>errors++)){
    bank.Tick(1,n);bank.Tick(82,n);
    Check(Near(v.Value,.61f*(100-n)/100f),"slider step "+n);
    v.Failures=1;
   }
   Check(Near(v.Value,.61f)&&errors==0,"clean exit and transient restore failure "+n);
  }
  var stop=new Target("stop",.75f);
  using(var bank=new DuckBank(()=>new List<IAppGain>{stop},error=>errors++)){
   bank.Tick(0,100);bank.Tick(100,100);
   Check(stop.Value==0,"full reduction");
   bank.Tick(101,-1);
   Check(stop.Released&&Near(stop.Value,.75f),"immediate disable");
  }
  using(var bank=new DuckBank(delegate{throw new InvalidOperationException();},error=>errors++)){
   bank.Tick(0,30);bank.Tick(500,30);Check(errors==1,"failed scan contained, no busy retry");
  }
 }
 static void Persistence(){
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".txt");
  try{
   var s=new SharedSettings{Phones=new[]{"a","b"},Mics=new[]{"i","j"}};
   s.Save(path);Check(SharedSettings.Load(path).Duck==0,"upgrade defaults to off");
   s.Duck=30;s.Save(path);var copy=SharedSettings.Load(path);
   Check(copy.Duck==30&&File.ReadAllLines(path).Length==10&&!copy.Mic[0]&&!copy.Mic[1],"roundtrip with no mic consent");
   Check(new SharedLevels(copy,"On","Checking",true,true,true).ContinueLocal(3).Duck==30,"eligible recheck keeps preference");
   File.WriteAllText(path+".duck","500");
   Check(SharedSettings.Load(path).Duck==0&&SharedSettings.Load(path).Phones[1]=="b","bad percentage leaves pair untouched");
   s.Duck=0;s.Save(path);Check(SharedSettings.Load(path).Duck==0&&!File.Exists(path+".duck"),"off persists");
  }finally{foreach(string suffix in new[]{"",".new",".duck",".duck.new"})File.Delete(path+suffix);}
 }
 static void Heartbeat(){
  var t=new Target("music",.8f);
  using(var worker=new DuckWorker("test",()=>new List<IAppGain>{t})){
   worker.Send(30);
   Check(SpinWait.SpinUntil(()=>Near(t.Value,.56f),2000),"separate controller attack");
   Check(SpinWait.SpinUntil(()=>Near(t.Value,.8f),2000),"restore on stalled audio worker");
  }
  Check(t.Released,"controller stopped");
 }
 public static int Run(){count=0;Speakers();Sensor();Volume();Persistence();Heartbeat();return count;}
}
