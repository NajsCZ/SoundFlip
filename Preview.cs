// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
class Preview {
 static void Main(){
  var ui=new Design{main="Headphones active",detail="Switching to your speakers when the headset turns off.",startup=true};
  ui.cfg.Head.Choose("h","Logitech G522 LIGHTSPEED");ui.cfg.Speakers.Choose("s","Razer Speakers");
  ui.cfg.Sensor=Config.G522;ui.cfg.SensorName="Logitech G522 LIGHTSPEED";
  ui.cfg.Enabled=ui.cfg.Head.Locked=ui.cfg.Speakers.Locked=true;
  using(var img=new Bitmap(Design.Width,Design.Height))using(var g=Graphics.FromImage(img)){
   ui.Frame(g);
   foreach(var area in Design.Areas){
    using(var item=new Bitmap(area.Value.Width,area.Value.Height))using(var draw=Graphics.FromImage(item)){
     ui.Widget(draw,area.Key,false,false);
     g.DrawImageUnscaled(item,area.Value.Location);
    }
   }
   img.Save("Preview.png");
  }
 }
}
