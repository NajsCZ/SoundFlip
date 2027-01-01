// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;

class Design {
 public const int Width=540,Height=622;
 public static Color Bg=Color.FromArgb(12,14,24), Panel=Color.FromArgb(25,29,45),
  Border=Color.FromArgb(51,57,79), White=Color.FromArgb(244,247,255),
  Muted=Color.FromArgb(170,179,205), Cyan=Color.FromArgb(43,231,247),
  Pink=Color.FromArgb(255,87,193), Green=Color.FromArgb(100,246,190);
 public static Image Logo=Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("Brand.png"));
 public static Dictionary<string,Rectangle> Areas=new Dictionary<string,Rectangle>{
  {"head",new Rectangle(24,180,422,76)},{"hlock",new Rectangle(452,180,64,76)},
  {"speakers",new Rectangle(24,266,422,76)},{"slock",new Rectangle(452,266,64,76)},
  {"sensor",new Rectangle(24,390,422,46)},{"refresh",new Rectangle(452,390,64,46)},
  {"auto",new Rectangle(24,450,492,56)},{"start",new Rectangle(24,516,492,38)},
  {"donate",new Rectangle(24,573,205,36)},{"source",new Rectangle(245,573,152,36)},{"contact",new Rectangle(398,573,118,36)}
 };
 public Config cfg=new Config();
 public string main="Checking audio",detail="Looking for your saved outputs.";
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
  Text(g,"SoundFlip",85,15,300,35,26,White,true);
  Text(g,"Automatic audio switching",86,47,370,23,14,Muted);
  Text(g,"v2.1.1",432,27,83,30,14,Muted,true,true);
  using(var brush=new LinearGradientBrush(new Rectangle(24,84,492,78),Color.FromArgb(21,42,55),Color.FromArgb(34,28,58),0f))
  using(var path=Box(24,84,492,78,15))g.FillPath(brush,path);
  Color tone=cfg.Enabled?Green:Muted;
  using(var b=new SolidBrush(Color.FromArgb(32,tone)))g.FillEllipse(b,38,100,20,20);
  using(var b=new SolidBrush(tone))g.FillEllipse(b,43,105,10,10);
  Text(g,main,65,94,435,30,18,White,true);
  Text(g,detail,39,123,459,28,14,Muted);
  Text(g,"Connection detection",24,352,490,32,14,Muted,true);
  using(var pen=new Pen(Border))g.DrawLine(pen,24,563,516,563);
 }
 public string Caption(string k){
  switch(k){
   case "head":return "Headphones: "+cfg.Head.Name;
   case "speakers":return "Speakers: "+cfg.Speakers.Name;
   case "hlock":return (cfg.Head.Locked?"Unlock":"Lock")+" headphones";
   case "slock":return (cfg.Speakers.Locked?"Unlock":"Lock")+" speakers";
   case "sensor":return cfg.Sensor==""?"Windows device availability":"USB  ·  "+cfg.SensorName;
   case "refresh":return "Scan receivers";
   case "auto":return "Automatic switching";
   case "start":return "Start with Windows";
   case "source":return "Open source";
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
  if(k=="head"||k=="speakers"){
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
   Text(g,item.Name!=""?item.Name:item.Id!=""?"Saved output":"Choose an output",62,32,w-103,31,16,item.Id==""?Muted:White,true);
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
   Card(g,fill,edge,1,1,w-3,h-3,11);
   Text(g,Caption(k),14,2,w-52,h-4,15,White);Down(g,w-23,h/2);
  }else if(k=="refresh"){
   Card(g,fill,edge,1,1,w-3,h-3,11);
   if(scanning)Text(g,"...",0,0,w,h,18,Cyan,true,true);
   else using(var p=Stroke(White)){
    g.DrawArc(p,22,13,20,20,-35,298);
    g.DrawLines(p,new[]{new Point(22,11),new Point(22,19),new Point(30,19)});
   }
  }else if(k=="auto"){
   bool on=cfg.Enabled;
   Card(g,fill,edge,1,1,w-3,h-3,12);
   Text(g,Caption(k),15,1,w-140,h-2,16,White,true);
   Text(g,on?"ON":"OFF",w-121,0,46,h,13,on?Green:Muted,true,true);
   Color track=on?Green:Border;
   Card(g,track,track,w-64,15,48,26,13);
   using(var brush=new SolidBrush(on?Bg:White))g.FillEllipse(brush,on?w-39:w-61,18,20,20);
  }else if(k=="start"){
   Card(g,startup?Cyan:Panel,startup||hot?Cyan:Muted,4,10,18,18,4);
   if(startup)using(var p=Stroke(Bg,2.3f))g.DrawLines(p,new[]{new Point(8,19),new Point(12,23),new Point(18,15)});
   Text(g,Caption(k),30,0,w-32,h,14,hot?White:Muted);
  }else if(k=="donate"){
   Card(g,hot?Color.FromArgb(255,218,101):Color.FromArgb(255,200,60),Color.FromArgb(255,200,60),1,1,w-3,h-3,10);
   Text(g,Caption(k),1,0,w-2,h,15,Color.FromArgb(11,31,72),true,true);
  }else if(k=="source"){
   Text(g,"</>",0,0,36,h,15,hot?White:Cyan,true,true);
   Text(g,"Open source",37,0,w-37,h,15,hot?Cyan:White,true);
  }else{
   g.TranslateTransform(-23,0);
   using(var p=Stroke(hot?Cyan:Muted,1.6f)){
    g.DrawRectangle(p,40,11,19,14);g.DrawLines(p,new[]{new Point(40,12),new Point(49,19),new Point(59,12)});
   }
   g.ResetTransform();
   Text(g,"Contact",43,0,w-43,h,15,hot?Cyan:White,true);
  }
  if(focus)using(var p=new Pen(White){DashStyle=DashStyle.Dot})g.DrawRectangle(p,3,3,w-7,h-7);
 }
}
