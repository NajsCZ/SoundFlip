// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

// Home and Devices share the header, status panel and utility buttons.
partial class Design {
 public const string SetupTitle="Choose your audio devices";
 public const string SetupHint="Select your main headset and speakers. A guest is optional.";
 public static readonly Dictionary<string,Rectangle> HomeAreas=new Dictionary<string,Rectangle>{
  {"report",new Rectangle(267,22,105,42)},
  {"page",new Rectangle(380,22,136,42)},
  {"first",new Rectangle(24,178,241,99)},{"secondHead",new Rectangle(275,178,241,99)},
  {"fallback",new Rectangle(24,286,492,67)},
  {"together",new Rectangle(24,370,241,78)},{"autoMics",new Rectangle(275,370,241,78)},
  {"switching",new Rectangle(24,457,241,78)},{"calls",new Rectangle(275,457,241,78)}
 };
 public static bool Footer(string k){
  return k=="start"||k=="share"||k=="donate"||k=="source"||k=="shareApp"||k=="star"||k=="contact";
 }
 public bool autoMics=false,home=true,together=false,sharing=false,hasSpeakers=false;
 public bool includeCalls=false,callIssue=false;
 public readonly string[] headNames={"",""},power={"",""};
 public string HomeLabel(string key){
  switch(key){
   case "report":return "Report";
   case "page":return home?"Devices":"Home";
   case "first":case "secondHead":
    int i=key=="first"?0:1;
    return (i==0?"Main headset":"Guest headset")+"  "+(headNames[i]==""?(i==0?"Choose headset":"Add headset (optional)"):headNames[i]+"  "+power[i]);
   case "fallback":return "Speakers  "+(cfg.Speakers.Id==""?"Choose speakers":cfg.Speakers.Name);
   case "switching":return "Automatic switching  "+(cfg.Enabled?"On":"Off");
   case "calls":return "Include calls  "+(includeCalls?(callIssue?"Check output":"On"):"Off");
   case "autoMics":return "Auto mics  "+(autoMics?"On":"Off");
   case "together":return "Auto share  "+(together?"On":"Off");
   default:return "";
  }
 }
 public static string Brief(string name){
  if(String.IsNullOrWhiteSpace(name))return "";
  return name.Replace(" LIGHTSPEED","").Replace(" Gaming Headset","");
 }
 static string SpeakerName(string name){
  if(String.IsNullOrEmpty(name))return "";
  int left=name.IndexOf('(');
  if(left>0&&name.EndsWith(")",StringComparison.Ordinal)&&name.Length>left+2){
   string inner=name.Substring(left+1,name.Length-left-2).Trim();
   int dash=inner.IndexOf(" - ",StringComparison.Ordinal);
   int n;
   if(dash>0&&int.TryParse(inner.Substring(0,dash),out n))inner=inner.Substring(dash+3);
   if(inner.Length>=4)return inner;
  }
  return name;
 }
 protected static void PhonesIcon(Graphics g,Color c,int x,int y){
  using(var p=Stroke(c,2.4f)){
   g.DrawArc(p,x,y,26,28,180,180);
   using(var l=Box(x,y+13,7,12,3))using(var r=Box(x+19,y+13,7,12,3)){g.DrawPath(p,l);g.DrawPath(p,r);}
  }
 }
 public void HomeButton(Graphics g,string k,bool hot,bool focus){
  Smooth(g);g.Clear(Bg);
  var r=HomeAreas[k];int w=r.Width,h=r.Height;
  Color body=hot?Color.FromArgb(36,43,65):Panel,line=hot?Muted:Border;
  if(k=="report"){
   Card(g,body,line,1,1,w-3,h-3,11);
   using(var p=Stroke(Cyan,1.7f))using(var shape=Box(13,11,15,19,3)){
    g.DrawPath(p,shape);
    g.DrawLine(p,17,17,24,17);g.DrawLine(p,17,21,24,21);g.DrawLine(p,17,25,21,25);
   }
   Text(g,"Report",32,0,w-38,h,15,White,true,true);
  }else if(k=="page"){
   Card(g,body,line,1,1,w-3,h-3,11);
   using(var p=Stroke(Cyan,1.8f)){
    if(home){
     for(int i=0;i<3;i++){
      int y=14+7*i,x=i==1?29:22;
      g.DrawLine(p,17,y,x-3,y);g.DrawLine(p,x+3,y,34,y);g.DrawEllipse(p,x-2.5f,y-2.5f,5,5);
     }
    }else{
     g.DrawLine(p,17,21,34,21);g.DrawLines(p,new[]{new Point(24,14),new Point(17,21),new Point(24,28)});
    }
   }
   Text(g,HomeLabel(k),40,0,w-48,h,15,White,true,true);
  }else if(k=="first"||k=="secondHead"){
   int i=k=="first"?0:1;
   var accent=i==0?Cyan:Pink;
   bool set=headNames[i]!="",on=power[i]=="On";
   Card(g,body,hot?accent:line,1,1,w-3,h-3,14);
   PhonesIcon(g,accent,16,16);
   Text(g,i==0?"MAIN":"GUEST",50,15,76,28,12,accent,true);
   if(set){
    var c=on?Green:Muted;
    string status=power[i]=="On"?"On":power[i]=="Off"?"Off":power[i]=="Waiting"?"Offline":power[i]=="Unknown"?"Unknown":"Checking";
    int size=status.Length<=3?51:88;
    Card(g,on?Color.FromArgb(20,62,59):Color.FromArgb(35,40,59),on?Color.FromArgb(30,83,75):Border,w-size-14,16,size,25,12);
    Text(g,status,w-size-14,15,size,26,12,c,true,true);
   }
   Text(g,set?Brief(headNames[i]):(i==0?"Choose headset":"Add headset"),14,50,w-40,34,16,set?White:accent,true);
   if(!sharing&&!together)Down(g,w-21,67);
  }else if(k=="fallback"){
   bool set=cfg.Speakers.Id!="";
   Color violet=Color.FromArgb(176,148,255);
   Card(g,body,line,1,1,w-3,h-3,13);
   using(var p=Stroke(violet,2.1f)){
    using(var shape=Box(18,18,22,31,4))g.DrawPath(p,shape);
    g.DrawEllipse(p,23,32,12,12);g.DrawEllipse(p,27,23,4,4);
   }
   Text(g,"SPEAKERS",54,7,204,21,12,violet,true);
   Text(g,set?SpeakerName(cfg.Speakers.Name):"Choose speakers",54,27,w-158,30,16,set?White:Muted,true);
   if(set&&!hasSpeakers)Text(g,"Offline",w-107,0,72,h,13,Muted,true,true);
   if(!sharing&&!together)Down(g,w-22,h/2);
  }else{
   bool pair=k=="together",mics=k=="autoMics",calls=k=="calls";
   bool on=pair?together:mics?autoMics:calls?includeCalls:cfg.Enabled;
   Color border=on?(mics?Color.FromArgb(153,64,125):calls?Color.FromArgb(102,81,151):Color.FromArgb(45,122,128)):line;
   Color fill=mics?Color.FromArgb(46,27,48):calls?Color.FromArgb(37,32,62):Color.FromArgb(19,41,53);
   Card(g,on&&!hot?fill:body,hot?Muted:border,1,1,w-3,h-3,13);
   Text(g,pair?"Auto share":mics?"Auto mics":calls?"Include calls":"Auto switch",16,10,w-90,26,17,White,true);
   string hint=pair?"Play on both headsets":mics?"Talk to each other":!calls?"Headsets or speakers":
     !on?"Discord & voice apps":!cfg.Enabled?"Auto switch paused":callIssue?"Check call output":"Follow PC audio";
   Text(g,hint,16,37,w-82,28,13,calls&&on&&callIssue?Color.FromArgb(255,201,60):Muted);
   Color track=on?Green:Border;
   Card(g,track,track,w-68,25,50,27,13);
   using(var b=new SolidBrush(on?Bg:White))g.FillEllipse(b,on?w-42:w-65,28,21,21);
  }
  if(focus)using(var p=new Pen(White){DashStyle=DashStyle.Dot})g.DrawRectangle(p,3,3,w-7,h-7);
 }
}
