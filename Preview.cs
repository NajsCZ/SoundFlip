// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
class Preview {
 static void Screen(Design ui,Bitmap img,Graphics g,string name){
  ui.Frame(g);
  foreach(var area in Design.Areas){
   if(ui.home&&!Design.Footer(area.Key))continue;
   using(var item=new Bitmap(area.Value.Width,area.Value.Height))using(var draw=Graphics.FromImage(item)){
    ui.Widget(draw,area.Key,false,false);
    g.DrawImageUnscaled(item,area.Value.Location);
   }
  }
  foreach(var area in Design.HomeAreas){
   if(!ui.home&&area.Key!="page")continue;
   using(var item=new Bitmap(area.Value.Width,area.Value.Height))using(var draw=Graphics.FromImage(item)){
    ui.HomeButton(draw,area.Key,false,false);
    g.DrawImageUnscaled(item,area.Value.Location);
   }
  }
  img.Save(name);
 }
 static void Main(){
  var ui=new Design{main=Design.SetupTitle,detail=Design.SetupHint};
  using(var img=new Bitmap(Design.Width,Design.Height))using(var g=Graphics.FromImage(img)){
   Screen(ui,img,g,"Preview.png");
   const string main="USB headset",guest="Bluetooth headset";
   ui.cfg.ChooseHead("h",main,false);ui.cfg.Head.Locked=true;
   ui.cfg.ChooseHead("h2",guest,true);ui.cfg.Speakers.Choose("s","Desktop speakers");
   ui.cfg.Enabled=ui.cfg.Head.Locked=ui.cfg.Speakers.Locked=true;
   ui.home=false;ui.headState="On";
   ui.main=guest+" active";
   ui.detail="2 of 2 headsets connected. The last one turned on has priority.";
   Screen(ui,img,g,"Devices.png");
   var example=new SharedSettings{Duck=30};
   example.Mic[0]=example.Mic[1]=true;
   example.Gain[0]=90;example.Gain[1]=115;example.Auto[1]=true;
   example.Voice=new Bridge("out","in","Stereo Mix","Line output",true);
   example.SendVoice=example.UseWindowsMic=true;
   var sharing=new SharedDesign(example){ValidPair=true,Active=true};
   sharing.Phones[0]=main;sharing.Phones[1]=guest;
   sharing.Mics[0]="USB microphone";sharing.Mics[1]="Bluetooth microphone";
   sharing.Power[0]=sharing.Power[1]="On";
   sharing.Meter[0]=.24f;sharing.Meter[1]=.055f;
   sharing.Meter[2]=.34f;sharing.Meter[3]=.16f;
   for(int page=0;page<2;page++){
   if(page==1){
    sharing.Automatic=sharing.Mirroring=true;
    sharing.AutoMics=true;example.Auto[1]=false;
    example.Voice=null;example.SendVoice=example.UseWindowsMic=false;
    example.GuestPid=SharedSettings.MirrorMain;
   }
   sharing.PaintScreen(g);
   foreach(var area in SharedDesign.Buttons){
    if(!sharing.ShowTile(area.Key))continue;
    using(var item=new Bitmap(area.Value.Width,area.Value.Height))using(var draw=Graphics.FromImage(item)){
     sharing.PaintButton(draw,area.Key,false,false);
     g.DrawImageUnscaled(item,area.Value.Location);
    }
   }
   img.Save(page==0?"Shared.png":"AutoShare.png");
   }
  }
 }
}
