// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Collections.Generic;

// Pixel layout and renderer shared by the Windows controls and offline preview.
sealed class SharedDesign : Design {
 public readonly SharedSettings Options;
 public readonly string[] Phones={"Choose headset","Choose headset"},Mics={"Choose mic","Choose mic"},Power={"Checking","Checking"};
 public readonly float[] Meter={0,0,0,0};
 public bool Mirroring=false,Automatic=false;
 public bool AutoMics=false,Holding=false,DuckFailed=false;
 public int Continuing=0;
 public string HoldInfo(){
  if(Continuing==3)return "PC audio and both local microphones are still on.";
  if(Continuing!=0)return "PC audio and the "+(Continuing==1?"main":"guest")+" microphone are still on.";
  return "Keeping PC audio on. Microphones are paused.";
 }
 public string[] Issues={"",""};
 public bool Live(int i){
  return Power[i]=="On"&&Options.Mic[i]&&Options.Gain[i]>0&&Issues[i]==""&&
   ((Options.Talk&&Power[1-i]=="On"&&Options.Volume[1-i]>0)||(Options.Voice!=null&&Options.SendVoice));
 }
 public string MicInfo(){
  for(int i=0;i<2;i++)if(Issues[i]!="")return (i==0?"Main":"Guest")+" microphone unavailable. Retrying…";
  if(AutoMics&&(!Options.Mic[0]||!Options.Mic[1]))
   return !Options.Mic[0]&&!Options.Mic[1]?"Waiting for both microphones.":(Options.Mic[0]?"Guest":"Main")+" microphone offline. Waiting to reconnect.";
  if(AutoMics){
   if(Options.Gain[0]==0&&Options.Gain[1]==0)return "Both microphones are muted. Tap a mic to unmute.";
   if(Options.Gain[0]==0||Options.Gain[1]==0)return (Options.Gain[0]==0?"Main":"Guest")+" microphone muted. Tap the mic to unmute.";
   if(Options.Volume[0]==0)return "Raise Partner volume to hear the guest.";
   if(Options.Volume[1]==0)return "Raise Guest volume so your guest can hear you.";
  }
  if(Live(0)&&Live(1))return Options.Talk?"Two-way talk is on. Both microphones are enabled.":"Both microphones are enabled for voice chat.";
  if(Live(0)||Live(1))return Live(0)?"Main mic only. Check the guest mic and partner volume.":"Guest mic only. Check the main mic and guest volume.";
  return "Both mics are muted. Open Sharing now for controls.";
 }
 public bool ShowTile(string k){
  if(Automatic&&AutoMics)return k!="talk"&&k!="send";
  return !Automatic||k=="primary"||k=="second"||k=="guide"||k=="guest"||k=="vol1";
 }
 public bool MirrorMode{get{return Mirroring||Options.GuestPid==SharedSettings.MirrorMain;}}
 public bool Active=false,Starting=false,Stopping=false,SpeakerReady=false,ValidPair=false;
 public string Notice="";
 public SharedDesign(SharedSettings options){Options=options;}
 public static readonly Dictionary<string,Rectangle> Buttons=Layout();
 static Dictionary<string,Rectangle> Layout(){
  var r=new Dictionary<string,Rectangle>();
  r.Add("guide",new Rectangle(380,19,136,42));
  for(int i=0;i<2;i++){
   int x=36+i*252;
   r.Add("phone"+i,new Rectangle(x,188,216,34));
   r.Add("micDevice"+i,new Rectangle(x,225,216,32));
   r.Add("gain"+i,new Rectangle(x,260,216,42));
   r.Add("vol"+i,new Rectangle(x,304,216,42));
   r.Add("mic"+i,new Rectangle(x,350,216,36));
  }
  r.Add("talk",new Rectangle(24,405,492,39));
  r.Add("duck",new Rectangle(24,448,492,39));
  r.Add("guest",new Rectangle(24,491,492,39));
  r.Add("send",new Rectangle(24,534,492,39));
  r.Add("second",new Rectangle(24,582,205,48));
  r.Add("primary",new Rectangle(238,582,278,48));
  return r;
 }
 public bool Busy{get{return Starting||Active||Stopping;}}
 public static int Slot(string key){return key.EndsWith("1",StringComparison.Ordinal)?1:0;}
 public static int VolumeAt(int x,int max){return Math.Max(0,Math.Min(max,(int)Math.Round((x-10)*max/196.0)));}
 const int DuckStart=238,DuckWidth=184;
 public static bool DuckTrack(int x){return x>=DuckStart-12&&x<=DuckStart+DuckWidth+12;}
 public static int DuckAt(int x){return Math.Max(0,Math.Min(100,(int)Math.Round((x-DuckStart)*100.0/DuckWidth)));}
 string DuckValue{get{return Options.Duck==0?"Off":Options.Duck+"%";}}
 public string Label(string key){
  int i=Slot(key);
  if(key.StartsWith("phone"))return "Headset "+(i+1)+"  "+Phones[i];
  if(key.StartsWith("micDevice"))return "Microphone "+(i+1)+"  "+Mics[i];
  if(key.StartsWith("gain"))return "Microphone "+(i+1)+" gain  "+Options.Gain[i]+"%";
  if(key.StartsWith("vol"))return (i==0?"Partner":"Guest")+" volume  "+Options.Volume[i]+"%";
  if(key.StartsWith("mic"))return "Headset "+(i+1)+"  "+(AutoMics?(Options.Gain[i]==0?"Unmute":"Mute"):Options.MicState(i));
  switch(key){
   case "guide":return "Home";
   case "talk":return "Hear each other";
   case "duck":return "Lower PC sound while talking  "+DuckValue;
   case "guest":return "Guest audio";
   case "send":return "Voice chat";
   case "second":return Busy&&!Automatic?"Mute both mics":"Setup guide";
   default:return Automatic?(AutoMics?"Mute both mics":"Turn off Auto share"):Stopping?"Stopping…":Starting?"Cancel setup":Active?"Stop sharing":"Start sharing";
  }
 }
 public void PaintScreen(Graphics g){
  Smooth(g);g.Clear(Bg);
  using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,Width,4),Cyan,Pink,0f))
   g.FillRectangle(brush,0,0,Width,3);
  g.DrawImage(Logo,24,16,50,50);
  Text(g,Automatic?"Auto share":"Shared mode",85,12,283,34,25,White,true);
  Text(g,"SoundFlip  3.0.1",86,43,285,24,14,Muted);
  using(var fill=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(24,78,491,65),Color.FromArgb(21,42,55),Color.FromArgb(34,28,58),0f))
  using(var box=Box(24,78,491,65,13))g.FillPath(fill,box);
  int on=0,live=0;
  for(int i=0;i<2;i++)if(Power[i]=="On"){
   on++;
   if(Live(i))live++;
  }
  bool off=Power[0]=="Off"&&Power[1]=="Off";
  string title=ValidPair?"Ready to share":"Choose two saved headsets";
  string info=ValidPair?"Press Start sharing to play on both headsets.":"Choose two headsets on Home first.";
  bool partner=Options.GuestPid==SharedSettings.PartnerOnly;
  if(ValidPair&&partner)info="Turn on both mics and Hear each other for two-way talk.";
  if(ValidPair&&MirrorMode)info="Turn on both mics and Hear each other for two-way talk.";
  if(Active){
   title=on==0?(off&&SpeakerReady?"Speakers active":"Waiting for headsets"):
    (on==1?"1 headset on":"Sharing on 2 headsets")+"   ·   "+(live==0?"Mics muted":live==1?"1 mic enabled":"2 mics enabled");
   info=on==0?(off&&SpeakerReady?"System audio on speakers. Both mics are muted.":"SoundFlip is keeping both mics muted."):
    Options.Voice==null?(partner?(live==2?"Two-way local talk. No call app needed.":"For two-way talk, enable both mics and Hear each other."):
     MirrorMode?"Mirroring main audio. Two-way talk is available.":"Local only. Apps still use their own microphone.") :
    !Options.SendVoice||live==0?"No voices sent to the combined input.":
    (Options.UseWindowsMic?"Windows input  ·  ":"Choose this input in your app  ·  ")+Options.Voice.Label;
  }
  if(Automatic){
   title=Active&&on==2?"Playing on both headsets":"Waiting for both headsets";
   info=Active&&on==2?"Turn off either headset to stop sharing.":"SoundFlip will start sharing when both headsets are on.";
  }
  if(Active&&on==2&&(AutoMics||Issues[0]!=""||Issues[1]!=""))info=MicInfo();
  if(Active&&Options.Duck>0&&DuckFailed)info="Check app volumes in Windows. See Report for details.";
  if(Holding){title="Checking headset power";info=HoldInfo();}
  if(Starting||Stopping){title=Stopping?"Stopping sharing":"Preparing audio";info=Notice;}
  using(var brush=new SolidBrush(Active?Green:Cyan))g.FillEllipse(brush,40,96,10,10);
  Text(g,title,57,84,446,28,17,White,true);Text(g,info,39,110,463,26,14,Muted);
  if(Automatic&&!AutoMics){
   for(int i=0;i<2;i++){
    int x=24+i*252;Color a=i==0?Cyan:Pink;
    Card(g,Panel,Border,x,160,239,201,14);
    PhonesIcon(g,a,x+104,179);
    Text(g,i==0?"MAIN":"GUEST",x+5,213,229,22,12,a,true,true);
    Text(g,Phones[i],x+6,234,227,32,17,White,true,true);
    Text(g,Power[i],x+5,265,229,25,14,Power[i]=="On"?Green:Muted,true,true);
    if(i==0){
     Text(g,"Main volume",x+5,301,229,23,14,White,true,true);
     Text(g,"Adjust in Windows",x+5,325,229,22,13,Muted,false,true);
    }
   }
   Card(g,Panel,Border,24,385,491,82,12);
   Text(g,"Microphones stay off",39,398,459,27,16,White,true);
   Text(g,"Select Auto mics on Home to talk to each other.",39,427,465,22,14,Muted);
   Text(g,"Close the window to keep Auto share running in the tray.",31,534,485,39,14,Muted);
   return;
  }
  if(Automatic&&AutoMics){
   Card(g,Panel,Border,25,406,489,36,11);
   Text(g,"Auto mics",38,405,126,39,15,White,true);
   Text(g,"Local talk when both headsets are on",166,405,339,39,14,Green);
   Text(g,"Tap a mic to mute it. “Mute both mics” disables Auto mics.",30,534,486,39,14,Muted);
  }
  for(int i=0;i<2;i++){
   int x=24+i*252;Color a=i==0?Cyan:Pink;
   Card(g,Panel,Border,x,155,239,241,14);
   using(var p=Stroke(a,1.9f)){
    g.DrawArc(p,x+16,166,17,18,180,180);
    using(var l=Box(x+16,174,4,8,2))using(var h=Box(x+29,174,4,8,2)){g.DrawPath(p,l);g.DrawPath(p,h);}
   }
   Text(g,i==0?"1  ·  MAIN":"2  ·  GUEST",x+41,161,111,25,12,a,true);
   Text(g,Power[i],x+153,161,79,25,13,Power[i]=="On"?Green:Muted,true,true);
  }
 }
 static void SmallMeter(Graphics g,string label,int x,float peak,Color accent){
  Text(g,label,x,0,33,39,11,Muted,true);
  double bars=peak>0?9*(1+Math.Log10(peak)/3.0):0;
  for(int j=0;j<9;j++)
   using(var pen=Stroke(bars>j?accent:Color.FromArgb(61,70,94),3.2f))
    g.DrawLine(pen,x+34+j*5,14,x+34+j*5,25);
 }
 static void Arrow(Graphics g,int x,int y){
  using(var pen=Stroke(Muted,1.8f))g.DrawLines(pen,new[]{new Point(x-5,y-2),new Point(x,y+3),new Point(x+5,y-2)});
 }
 public void PaintButton(Graphics g,string k,bool hot,bool focus){
  Smooth(g);g.Clear(Bg);
  int i=Slot(k),w=Buttons[k].Width,h=Buttons[k].Height;
  var a=i==0?Cyan:Pink;
  var panel=hot?Color.FromArgb(38,45,68):Panel;
  var line=hot?Muted:Border;
  if(k.StartsWith("phone")||k.StartsWith("micDevice")){
   bool phone=k.StartsWith("phone");
   g.Clear(Panel);Card(g,Color.FromArgb(17,21,34),Busy||Automatic?Border:line,1,1,w-3,h-3,8);
   if(!phone){
    using(var pen=Stroke(Muted,1.6f))using(var p=Box(14,6,6,12,3)){
     g.DrawPath(pen,p);g.DrawArc(pen,11,10,12,11,0,180);g.DrawLine(pen,17,21,17,24);
    }
   }
   int x=phone?10:29;
   Text(g,phone?Phones[i]:Mics[i],x,0,w-x-(Busy||Automatic?8:27),h,phone?15:13,phone?White:Muted,phone);
   if(!Busy&&!Automatic)Arrow(g,w-18,h/2);
  }else if(k.StartsWith("vol")||k.StartsWith("gain")){
   g.Clear(Panel);bool gain=k.StartsWith("gain");
   int value=gain?Options.Gain[i]:Options.Volume[i],max=gain?150:100;
   Text(g,gain?"Mic volume":i==0?"Partner volume":"Guest volume",3,0,150,20,13,Muted,true);
   Text(g,value+"%",155,0,60,20,14,a,true,true);
   int pos=10+(int)Math.Round(196.0*value/max);
   using(var p=Stroke(Border,5))g.DrawLine(p,10,30,206,30);
   using(var p=Stroke(a,5))if(pos>10)g.DrawLine(p,10,30,pos,30);
   using(var brush=new SolidBrush(hot?White:a))g.FillEllipse(brush,pos-6,24,12,12);
  }else if(k.StartsWith("mic")){
   g.Clear(Panel);
   bool on=(Holding?(Continuing&(1<<i))!=0:Options.Mic[i])&&Options.Gain[i]>0&&Issues[i]=="";
   Card(g,on?Color.FromArgb(32,a):Color.FromArgb(17,21,34),on?a:line,1,1,w-3,h-3,9);
   string label=Issues[i]!=""?"Retrying":AutoMics?(Options.Gain[i]==0?"Muted":on?"Mic on":"Waiting"):Options.MicState(i);
   Text(g,label,10,0,80,h,14,on?a:Muted,true);
   if(!Automatic)Arrow(g,83,17);
   double bars=Meter[i]>0?15*(1+Math.Log10(Meter[i])/2.7):0;
   for(int j=0;j<15;j++){
    var color=on&&bars>j?(j>=14?Color.FromArgb(255,191,85):a):Color.FromArgb(61,70,94);
    using(var pen=Stroke(color,3.8f))g.DrawLine(pen,104+j*7,13,104+j*7,23);
   }
  }else if(k=="duck"){
   Card(g,panel,line,1,1,w-3,h-3,11);
   Text(g,"Lower PC sound while talking",13,0,DuckStart-22,h,14,White,true);
   int pos=DuckStart+(int)Math.Round(DuckWidth*Options.Duck/100.0),cy=h/2;
   using(var rail=Stroke(Border,5))g.DrawLine(rail,DuckStart,cy,DuckStart+DuckWidth,cy);
   if(Options.Duck>0){
    using(var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(DuckStart-3,0,DuckWidth+6,h),Cyan,Pink,0f))
    using(var fill=new Pen(gradient,5){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round})
     g.DrawLine(fill,DuckStart,cy,pos,cy);
   }
   using(var thumb=new SolidBrush(Options.Duck>0||hot?White:Muted))g.FillEllipse(thumb,pos-6,cy-6,12,12);
   Text(g,DuckValue,434,0,51,h,14,Options.Duck>0?Cyan:Muted,true,true);
  }else if(k=="talk"||k=="send"||k=="guest"){
   bool talk=k=="talk",guest=k=="guest",toggle=talk||(!guest&&Active&&Options.Voice!=null);
   bool on=talk?Options.Talk:Options.SendVoice;
   Card(g,panel,line,1,1,w-3,h-3,11);
   Text(g,Label(k),13,0,164,h,15,White,true);
   string value=talk?"Two-way local talk":guest?(MirrorMode?SharedSettings.MirrorName:Options.GuestName):
    Options.Voice==null?"Local only":Options.Voice.Label;
   if(guest&&Active){
    Text(g,value,159,0,157,h,13,White);
    SmallMeter(g,"IN",320,Meter[2],Cyan);SmallMeter(g,"OUT",400,Meter[3],Pink);
   }else Text(g,value,175,0,toggle?245:268,h,14,talk?Muted:White);
   if(toggle){
    var color=on?Green:Border;Card(g,color,color,w-59,8,43,23,11);
    using(var brush=new SolidBrush(on?Bg:White))g.FillEllipse(brush,on?w-36:w-56,11,17,17);
   }else if(!Busy&&!Automatic)Arrow(g,w-26,h/2);
  }else{
   bool primary=k=="primary";
   var color=Busy||Automatic?Pink:Cyan;
   Card(g,primary?(hot?White:color):panel,primary?color:line,1,1,w-3,h-3,11);
   Text(g,Label(k),1,0,w-2,h,k=="guide"?14:16,primary?Bg:White,true,true);
  }
  if(focus)using(var pen=new Pen(White){DashStyle=System.Drawing.Drawing2D.DashStyle.Dot})g.DrawRectangle(pen,3,3,w-7,h-7);
 }
}
