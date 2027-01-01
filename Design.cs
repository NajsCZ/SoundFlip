// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;

partial class Design {
 public const int Width=540,Height=650;
 public static Color Bg=Color.FromArgb(12,14,24), Panel=Color.FromArgb(25,29,45),
  Border=Color.FromArgb(51,57,79), White=Color.FromArgb(244,247,255),
  Muted=Color.FromArgb(170,179,205), Cyan=Color.FromArgb(43,231,247),
  Pink=Color.FromArgb(255,87,193), Green=Color.FromArgb(100,246,190);
 static Image LoadLogo(){
  try{
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Brand.png"))
   using(var original=Image.FromStream(stream))return new Bitmap(original);
  }catch(Exception){return SystemIcons.Application.ToBitmap();}
 }
 public static Image Logo=LoadLogo();
 public static Dictionary<string,Rectangle> Areas=new Dictionary<string,Rectangle>{
  {"profiles",new Rectangle(24,178,236,40)},{"add",new Rectangle(268,178,196,40)},{"remove",new Rectangle(472,178,44,40)},
  {"head",new Rectangle(24,232,422,76)},{"hlock",new Rectangle(452,232,64,76)},
  {"speakers",new Rectangle(24,318,422,76)},{"slock",new Rectangle(452,318,64,76)},
  {"sensor",new Rectangle(24,404,492,70)},
  {"auto",new Rectangle(24,486,492,56)},{"start",new Rectangle(24,550,265,38)},{"share",new Rectangle(296,549,220,38)},
  {"donate",new Rectangle(24,601,90,36)},{"source",new Rectangle(120,601,126,36)},
  {"shareApp",new Rectangle(249,601,105,36)},{"star",new Rectangle(357,601,60,36)},
  {"contact",new Rectangle(423,601,93,36)}
 };
 public Config cfg=new Config();
 public string main="Checking audio",detail="Looking for your saved outputs.";
 public string headState="Checking";
 public bool startup=false,scanning=false;
 public static void Smooth(Graphics g){
  g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;
 }
 public static GraphicsPath Box(int x,int y,int w,int h,int r){
  var p=new GraphicsPath();int d=r*2;
  p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
  p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 public static void Card(Graphics g,Color body,Color line,int x,int y,int w,int h,int r){
  using(var path=Box(x,y,w,h,r))using(var b=new SolidBrush(body))using(var pen=new Pen(line)){
   g.FillPath(b,path);g.DrawPath(pen,path);
  }
 }
 public static void Text(Graphics g,string value,int x,int y,int w,int h,int size,Color color,bool bold=false,bool center=false){
  using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(color))using(var fmt=new StringFormat()){
   fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;fmt.LineAlignment=StringAlignment.Center;
   fmt.FormatFlags=StringFormatFlags.NoWrap;fmt.Trimming=StringTrimming.EllipsisCharacter;
   g.DrawString(value??"",f,b,new RectangleF(x,y,w,h),fmt);
  }
 }
 public static Pen Stroke(Color c,float w=2){
  return new Pen(c,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
 }
 static void Down(Graphics g,int x,int y){
  using(var p=Stroke(Muted,1.8f))g.DrawLines(p,new[]{new Point(x-5,y-2),new Point(x,y+3),new Point(x+5,y-2)});
 }
 public void Frame(Graphics g){
  Smooth(g);g.Clear(Bg);
  using(var spectrum=new LinearGradientBrush(new Rectangle(0,0,Width,4),Cyan,Pink,0f)){
   spectrum.InterpolationColors=new ColorBlend{Colors=new[]{Cyan,Color.FromArgb(71,106,255),Color.FromArgb(173,72,246),Pink},Positions=new[]{0f,.38f,.68f,1f}};
   g.FillRectangle(spectrum,0,0,Width,3);
  }
  g.DrawImage(Logo,24,18,51,51);
  Text(g,home?"SoundFlip":"Devices",85,15,285,35,26,White,true);
  Text(g,home?"v3.0.1":"Headsets and speakers",86,47,288,23,14,Muted);

  using(var brush=new LinearGradientBrush(new Rectangle(24,84,492,78),Color.FromArgb(21,42,55),Color.FromArgb(34,28,58),0f))
  using(var path=Box(24,84,492,78,15))g.FillPath(brush,path);
  Color tone=cfg.Enabled?Green:Muted;
  using(var b=new SolidBrush(Color.FromArgb(32,tone)))g.FillEllipse(b,38,100,20,20);
  using(var b=new SolidBrush(tone))g.FillEllipse(b,43,105,10,10);
  Text(g,main,65,94,435,30,18,White,true);
  Text(g,detail,39,123,459,28,14,Muted);
  using(var pen=new Pen(Border))g.DrawLine(pen,24,591,516,591);
 }
 public string Caption(string k){
  switch(k){
   case "profiles":return "Edit headset  "+(cfg.Selected+1)+" of "+cfg.Heads.Count;
   case "add":return "Add headset";
   case "remove":return "Remove selected headset";
   case "head":return "Headphones: "+cfg.Head.Name;
   case "speakers":return "Speakers: "+cfg.Speakers.Name;
   case "hlock":return (cfg.Head.Locked?"Unlock":"Lock")+" headphones";
   case "slock":return (cfg.Speakers.Locked?"Unlock":"Lock")+" speakers";
   case "sensor":return cfg.Head.Id==""?"Choose your headphones first":
    cfg.Head.Sensor==""?"Bluetooth or cable  ·  Windows":"USB receiver  ·  "+cfg.Head.SensorName;
   case "auto":return "Automatic switching";
   case "share":return sharing?"Sharing now":"Shared mode";
   case "start":return "Start with Windows";
   case "source":return "Open source";
   case "shareApp":return "Share app";
   case "star":return "Star on GitHub";
   case "donate":return "Donate with PayPal";
   default:return "Contact";
  }
 }
 public void Widget(Graphics g,string k,bool hot,bool focus){
  Smooth(g);g.Clear(Bg);
  var r=Areas[k];int w=r.Width,h=r.Height;
  bool head=k=="head"||k=="hlock";
  Choice item=head?cfg.Head:cfg.Speakers;
  Color accent=head?Cyan:Pink;
  Color fill=hot?Color.FromArgb(37,44,65):Panel;
  Color edge=hot?Muted:Border;
  if(k=="profiles"){
   Card(g,fill,edge,1,1,w-3,h-3,11);
   Text(g,Caption(k),15,0,w-45,h,14,White,true);Down(g,w-23,h/2);
  }else if(k=="add"){
   Card(g,hot?Color.FromArgb(25,70,81):Color.FromArgb(17,44,57),Color.FromArgb(50,121,139),1,1,w-3,h-3,11);
   using(var p=Stroke(Cyan,2)){
    g.DrawLine(p,29,20,41,20);g.DrawLine(p,35,14,35,26);
   }
   Text(g,Caption(k),54,0,w-58,h,15,Cyan,true);
  }else if(k=="remove"){
   bool editable=!cfg.Head.Locked&&cfg.Head.Id!="";
   Card(g,fill,hot&&editable?Pink:Border,1,1,w-3,h-3,11);
   using(var pen=Stroke(editable?Pink:Muted,1.7f)){
    g.DrawLine(pen,13,14,30,14);g.DrawLine(pen,19,11,24,11);
    g.DrawLines(pen,new[]{new Point(15,17),new Point(16,28),new Point(27,28),new Point(28,17)});
    g.DrawLine(pen,20,18,20,24);g.DrawLine(pen,23,18,23,24);
   }
  }else if(k=="head"||k=="speakers"){
   Card(g,fill,edge,1,1,w-3,h-3,13);
   using(var p=Stroke(accent,2.4f)){
    if(head){
     g.DrawArc(p,19,24,27,29,180,180);
     using(var l=Box(19,37,8,13,3))using(var rr=Box(38,37,8,13,3)){g.DrawPath(p,l);g.DrawPath(p,rr);}
    }else{
     using(var path=Box(21,21,23,34,4))g.DrawPath(p,path);
     g.DrawEllipse(p,26,37,13,13);g.DrawEllipse(p,30,27,5,5);
    }
   }
   Text(g,head?"HEADPHONES":"SPEAKERS",62,10,330,24,12,accent,true);
   if(head&&item.Id!=""){
    Color stateColor=headState=="On"?Green:Muted;
    Text(g,headState,300,9,76,24,12,stateColor,true,true);
   }
   string label=head?cfg.Head.FriendlyName:item.Name;
   Text(g,label!=""?label:item.Id!=""?"Saved output":"Choose an output",62,32,w-103,31,16,item.Id==""?Muted:White,true);
   if(!item.Locked)Down(g,w-23,h/2);
  }else if(k=="hlock"||k=="slock"){
   bool locked=item.Locked;
   Card(g,locked?Color.FromArgb(32,accent):fill,locked?Color.FromArgb(hot?230:110,accent):edge,1,1,w-3,h-3,13);
   using(var pen=Stroke(locked?accent:Muted,2.2f)){
    using(var a=Box(22,35,20,16,3))g.DrawPath(pen,a);
    int x=locked?25:11;
    g.DrawArc(pen,x,22,14,15,180,180);g.DrawLine(pen,x+14,29,x+14,35);
    g.DrawLine(pen,x,29,x,locked?35:30);g.DrawLine(pen,32,42,32,45);
   }
  }else if(k=="sensor"){
   Card(g,fill,edge,1,1,w-3,h-3,13);
   Text(g,"Headset detection",15,7,w-120,24,13,Muted,true);
   Text(g,scanning?"Looking for USB receivers…":Caption(k),15,29,w-120,31,15,White);
   if(cfg.Head.Id!=""){
    Text(g,"Change",w-99,0,66,h,14,Cyan,true,true);
    Down(g,w-21,h/2);
   }
  }else if(k=="auto"){
   bool on=cfg.Enabled;
   Card(g,fill,edge,1,1,w-3,h-3,12);
   Text(g,Caption(k),15,1,w-140,h-2,16,White,true);
   Text(g,on?"ON":"OFF",w-121,0,46,h,13,on?Green:Muted,true,true);
   Color track=on?Green:Border;
   Card(g,track,track,w-64,15,48,26,13);
   using(var brush=new SolidBrush(on?Bg:White))g.FillEllipse(brush,on?w-39:w-61,18,20,20);
  }else if(k=="share"){
   Card(g,hot?Color.FromArgb(30,64,78):Color.FromArgb(22,39,55),Color.FromArgb(43,117,131),1,1,w-3,h-3,10);
   using(var p=Stroke(Cyan,1.8f)){
    g.DrawEllipse(p,17,10,7,7);g.DrawArc(p,13,20,15,12,190,160);
    g.DrawEllipse(p,29,10,7,7);g.DrawArc(p,25,20,15,12,230,120);
    g.DrawLines(p,new[]{new Point(w-23,14),new Point(w-18,19),new Point(w-23,24)});
   }
   Text(g,Caption(k),47,0,w-80,h,15,Cyan,true,true);
  }else if(k=="start"){
   Card(g,startup?Cyan:Panel,startup||hot?Cyan:Muted,4,10,18,18,4);
   if(startup)using(var p=Stroke(Bg,2.3f))g.DrawLines(p,new[]{new Point(8,19),new Point(12,23),new Point(18,15)});
   Text(g,Caption(k),30,0,w-32,h,14,hot?White:Muted);
  }else if(k=="donate"){
   Card(g,hot?Color.FromArgb(255,218,101):Color.FromArgb(255,200,60),Color.FromArgb(255,200,60),1,1,w-3,h-3,10);
   Text(g,"Donate",1,0,w-2,h,14,Color.FromArgb(11,31,72),true,true);
  }else if(k=="source"){
   Text(g,"</>",0,0,32,h,14,hot?White:Cyan,true,true);
   Text(g,Caption(k),32,0,w-32,h,14,hot?Cyan:White,true);
  }else if(k=="shareApp"){
   using(var p=Stroke(hot?White:Green,1.7f)){
    g.DrawLine(p,11,17,18,13);g.DrawLine(p,11,19,18,23);
    g.DrawEllipse(p,5,15,6,6);g.DrawEllipse(p,18,9,6,6);g.DrawEllipse(p,18,21,6,6);
   }
   Text(g,Caption(k),28,0,w-28,h,14,hot?Green:White,true);
  }else if(k=="star"){
   var gold=Color.FromArgb(255,204,86);
   using(var p=Stroke(hot?gold:Muted,1.6f)){
    p.LineJoin=LineJoin.Round;
    g.DrawPolygon(p,new[]{new Point(13,9),new Point(16,15),new Point(23,16),new Point(18,21),
     new Point(19,27),new Point(13,24),new Point(7,27),new Point(8,21),new Point(3,16),new Point(10,15)});
   }
   Text(g,"Star",26,0,w-26,h,14,hot?gold:Muted,true);
  }else{
   using(var p=Stroke(hot?Cyan:Muted,1.6f)){
    g.DrawRectangle(p,5,11,18,14);g.DrawLines(p,new[]{new Point(5,12),new Point(14,19),new Point(23,12)});
   }
   Text(g,Caption(k),28,0,w-28,h,14,hot?Cyan:White,true);
  }
  if(focus)using(var p=new Pen(White){DashStyle=DashStyle.Dot})g.DrawRectangle(p,3,3,w-7,h-7);
 }
}
