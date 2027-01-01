// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

[assembly: AssemblyTitle("SoundFlip")]
[assembly: AssemblyProduct("SoundFlip")]
[assembly: AssemblyDescription("Automatic audio switching for Windows")]
[assembly: AssemblyVersion("2.1.3.0")]
[assembly: AssemblyFileVersion("2.1.3.0")]

sealed class Tile:Button {
 public string Key;
 readonly Design design;
 bool hovering;
 public Tile(string key,Design d){
  design=d;Key=key;Bounds=Design.Areas[key];Cursor=Cursors.Hand;
  FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
  BackColor=Design.Bg;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
 }
 protected override void OnMouseEnter(EventArgs e){hovering=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovering=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnPaint(PaintEventArgs e){design.Widget(e.Graphics,Key,hovering,Focused&&ShowFocusCues);}
}
sealed class SoundFlip:Form {
 static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G522Switch"),
  configPath=Path.Combine(folder,"SoundFlip.txt"),legacyPath=Path.Combine(folder,"settings.txt");
 const string runKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 readonly Design ui=new Design();
 Config C {get{return ui.cfg;}}
 readonly Router router=new Router();
 readonly Timer timer=new Timer{Interval=1000};
 readonly NotifyIcon tray=new NotifyIcon{Text="SoundFlip - Click to open, right-click for Exit"};
 readonly TrayLifetime lifetime;
 readonly ToolTip tip=new ToolTip{ShowAlways=true};
 readonly Dictionary<string,Tile> controls=new Dictionary<string,Tile>();
 List<Receiver> receivers=new List<Receiver>();
 bool ready,busy,closing,problemSaving;
 int generation;
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
 static Icon LoadIcon(Size sz){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("SoundFlip.ico"))
   using(var icon=new Icon(stream,sz))return (Icon)icon.Clone();
 }
 public SoundFlip(bool quiet){
  Text="SoundFlip";AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(Design.Width,Design.Height);
  FormBorderStyle=FormBorderStyle.FixedSingle;StartPosition=FormStartPosition.CenterScreen;
  DoubleBuffered=true;MaximizeBox=false;BackColor=Design.Bg;
  Icon=LoadIcon(new Size(32,32));tray.Icon=LoadIcon(SystemInformation.SmallIconSize);
  foreach(var pair in Design.Areas){
   var tile=new Tile(pair.Key,ui);
   tile.Click+=delegate{HandleClick(tile);};controls.Add(pair.Key,tile);Controls.Add(tile);
  }
  lifetime=new TrayLifetime(Hide,Close);
  tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Restore();};
  tray.ContextMenuStrip=new ContextMenuStrip();
  tray.ContextMenuStrip.Items.Add("Open SoundFlip",null,delegate{Restore();});
  tray.ContextMenuStrip.Items.Add("Exit",null,delegate{lifetime.Exit();});
  Resize+=delegate{if(ready&&tray.Visible&&WindowState==FormWindowState.Minimized)Hide();};
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   lifetime.OnClosing(e,ready&&tray.Visible);
  };
  FormClosed+=delegate{
   closing=true;timer.Stop();tray.Visible=false;
   timer.Dispose();tip.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();
  };
  timer.Tick+=delegate{Poll();};
  Shown+=delegate{Init(quiet);};
 }
 void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
 protected override void OnPaint(PaintEventArgs e){ui.Frame(e.Graphics);}
 void Status(string title,string detail){
  if(problemSaving){title="Settings could not be saved";detail="Check write access to your Local AppData folder.";}
  if(ui.main==title&&ui.detail==detail)return;
  ui.main=title;ui.detail=detail;
  Invalidate(new Rectangle(20,80,500,86));
 }
 void Redraw(){
  foreach(var kv in controls){
   string k=kv.Key;
   string help=ui.Caption(k);
   kv.Value.AccessibleName=help;
   if(k=="hlock"||k=="slock")help+=". Keep this output selected while it is offline.";
   if(k=="source")help="Open the local source folder, MIT license and build instructions.";
   if(k=="sensor")help="Select the USB receiver or use Windows device availability for Bluetooth.";
   if(k=="auto")help+=C.Enabled?" is on. Click to pause.":" is off. Click to start.";
   tip.SetToolTip(kv.Value,help);
  }
  Invalidate(true);
 }
 void Save(){
  try{C.Save(configPath);problemSaving=false;}
  catch(Exception){problemSaving=true;Status("","");}
 }
 void Changed(){
  generation++;router.Reset();Save();Redraw();
  Status(C.Enabled?"Checking outputs":"Switching paused","Your device choices are saved.");
  if(ready&&!busy)Poll();
 }
 void SetStartup(bool on){
  if(on&&!Detector.Valid()){MessageBox.Show(this,"Cannot enable startup. Check the original HeadsetControl.exe file.","SoundFlip");return;}
  using(var key=Registry.CurrentUser.CreateSubKey(runKey)){
   string previous=key.GetValue("G522Switch") as string;
   if(!string.IsNullOrEmpty(previous)&&!StartupChoice.IsCurrent(previous,Application.ExecutablePath)){
    if(!on){ui.startup=false;return;}
    if(MessageBox.Show(this,"An existing startup entry points to another copy. Replace it with this copy?\n"+Application.ExecutablePath,"SoundFlip",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   }
   if(on)key.SetValue("G522Switch","\""+Application.ExecutablePath+"\" /tray");
   else key.DeleteValue("G522Switch",false);
   ui.startup=on;
  }
 }
 async void Init(bool quiet){
  try{
   int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);
   Directory.CreateDirectory(folder);
   string path=File.Exists(configPath)?configPath:legacyPath;
   bool first=!File.Exists(path);
   if(!first)ui.cfg=Config.Load(File.ReadAllLines(path));
   if(!Detector.Valid()){MessageBox.Show(this,"Extract the full ZIP. The original HeadsetControl.exe must be next to SoundFlip.exe.","SoundFlip");lifetime.Exit();return;}
   using(var reg=Registry.CurrentUser.OpenSubKey(runKey))
    ui.startup=reg!=null&&StartupChoice.IsCurrent(reg.GetValue("G522Switch") as string,Application.ExecutablePath);
   tray.Visible=true;
   if(quiet&&C.Enabled)Hide();
   Redraw();
   if(first){
    try{
     var devices=Audio.Scan();
     foreach(var d in devices)if(d.Value.IndexOf("G522",StringComparison.OrdinalIgnoreCase)>=0){
      C.Head.Choose(d.Key,d.Value);C.Sensor=Config.G522;C.SensorName="Logitech G522 LIGHTSPEED";break;
     }
    }catch(COMException){}
   }
   ready=true;Save();Redraw();Poll();
   await Scan(false,first);
  }catch(Exception e){
   if(closing)return;
   MessageBox.Show(this,"Could not start SoundFlip. "+e.Message,"SoundFlip");
   lifetime.Exit();
  }
 }
 async Task Scan(bool show,bool first=false){
  if(ui.scanning||closing)return;
  int original=generation;
  ui.scanning=true;controls["refresh"].Invalidate();
  try{
   receivers=await Task.Run(()=>Detector.Discover());
   if(closing)return;
   if(first&&original==generation&&C.Sensor==""&&receivers.Count==1&&!C.Enabled&&!C.Head.Locked){
    C.Sensor=receivers[0].Id;C.SensorName=receivers[0].Name;Changed();
   }
   if(show&&Visible)SensorMenu();
  }finally{if(!closing){ui.scanning=false;controls["refresh"].Invalidate();}}
 }
 async void Poll(){
  if(!ready||closing||busy)return;
  busy=true;timer.Stop();timer.Interval=1000;int tick=generation;
  try{
   string sensor=C.Sensor,raw="";
   if(sensor!=""&&C.Pair)raw=await Task.Run(()=>Detector.Probe(sensor));
   if(closing||generation!=tick)return;
   var outputs=Audio.Scan();
   string oldHead=C.Head.Name,oldSpeaker=C.Speakers.Name;
   string state=router.Evaluate(C,outputs,raw,Audio.Set);
   if(oldHead!=C.Head.Name||oldSpeaker!=C.Speakers.Name){Save();Redraw();}
   switch(state){
    case "setup":Status("Choose your outputs","Select headphones and speakers, then lock each choice.");break;
    case "unknown":Status(C.Enabled?"Automatic switching":"Switching paused",
     C.Head.Locked?"Your saved outputs will be kept.":raw);break;
    case "checking":timer.Interval=150;break;
    case "testOn":Status("Switching paused","Headset detected. Turn it off to test detection.");break;
    case "testOff":Status("Switching paused","Headset off. Turn it on to test detection.");break;
    case "waitSpeakers":case "waitHead":Status("Automatic switching","Your saved outputs will be kept.");break;
    case "head":Status("Headphones active","Switching to your speakers when the headset turns off.");break;
    case "speakers":Status("Speakers active","Switching to your headphones when they connect.");break;
   }
  }catch(Exception){
   router.Reset();
   if(!closing)Status("Windows audio is starting","Your selections are saved. Retrying automatically.");
  }finally{
   busy=false;
   if(!closing){if(tick!=generation)timer.Interval=50;timer.Start();}
  }
 }
 ContextMenuStrip MenuFor(){
  var menu=new ContextMenuStrip{Font=new Font("Segoe UI",10),ShowCheckMargin=true,ShowImageMargin=false};
  menu.Closed+=delegate{if(!closing)BeginInvoke(new Action(menu.Dispose));};return menu;
 }
 static void Entry(ContextMenuStrip menu,string name,bool selected,Action callback){
  var row=new ToolStripMenuItem(name.Replace("&","&&")){Checked=selected,Enabled=callback!=null};
  if(callback!=null)row.Click+=delegate{callback();};menu.Items.Add(row);
 }
 void SensorMenu(){
  var menu=MenuFor();
  Entry(menu,"Windows device availability (Bluetooth / plug-in)",C.Sensor=="",delegate{
   if(C.Sensor=="")return;
   C.Sensor=C.SensorName="";C.Enabled=false;Changed();
  });
  menu.Items.Add(new ToolStripSeparator());
  if(receivers.Count==0)Entry(menu,"No additional USB receivers to select",false,null);
  foreach(var r in receivers){
   Receiver rx=r;
   Entry(menu,"USB  ·  "+rx.Name,C.Sensor==rx.Id,delegate{
    if(C.Sensor==rx.Id)return;
    C.Sensor=rx.Id;C.SensorName=rx.Name;C.Enabled=false;Changed();
   });
  }
  if(C.Sensor!=""&&!receivers.Exists(x=>x.Id==C.Sensor))
   Entry(menu,"Saved  ·  "+C.SensorName,true,null);
  Entry(menu,"Scan USB receivers again",false,async delegate{await Scan(true);});
  menu.Show(controls["sensor"],new Point(0,46));
 }
 void OutputMenu(bool head){
  Choice chosen=head?C.Head:C.Speakers,other=head?C.Speakers:C.Head;
  if(chosen.Locked){tip.Show("Use the padlock to edit this output.",controls[head?"head":"speakers"],15,53,2300);return;}
  var outputs=Audio.Scan();var menu=MenuFor();
  foreach(var d in outputs){
   string id=d.Key,label=d.Value;
   Entry(menu,label,chosen.Id==id,delegate{
    if(chosen.Id==id)return;
    if(String.Equals(other.Id,id,StringComparison.OrdinalIgnoreCase)){
     MessageBox.Show(this,"Select different outputs for headphones and speakers.","SoundFlip");return;
    }
    chosen.Choose(id,label);C.Enabled=false;
    if(head&&label.IndexOf("G522",StringComparison.OrdinalIgnoreCase)>=0){
     C.Sensor=Config.G522;C.SensorName="Logitech G522 LIGHTSPEED";
    }else if(head&&C.Sensor==Config.G522){C.Sensor=C.SensorName="";}
    Changed();
   });
  }
  if(outputs.Count==0)Entry(menu,"Connect an audio device to choose it",false,null);
  menu.Show(controls[head?"head":"speakers"],new Point(0,76));
 }
 async void HandleClick(Tile t){
  if(!ready||closing)return;
  try{
   switch(t.Key){
    case "head":case "speakers":OutputMenu(t.Key=="head");break;
    case "hlock":case "slock":
     var o=t.Key=="hlock"?C.Head:C.Speakers;
     if(o.Id==""){OutputMenu(t.Key=="hlock");return;}
     o.Locked=!o.Locked;Save();Redraw();break;
    case "sensor":SensorMenu();break;
    case "refresh":await Scan(true);break;
    case "auto":
     if(!C.Pair){MessageBox.Show(this,"Choose both audio outputs first.","SoundFlip");return;}
     C.Enabled=!C.Enabled;Changed();break;
    case "start":SetStartup(!ui.startup);Redraw();break;
    case "source":
     string src=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Source");
     if(!Directory.Exists(src))src=AppDomain.CurrentDomain.BaseDirectory;
     if(!File.Exists(Path.Combine(src,"SoundFlip.cs"))){
      MessageBox.Show(this,"Extract the complete SoundFlip ZIP to access the source code.","SoundFlip");return;
     }
     System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(src){UseShellExecute=true,Verb="open"});
     break;
    case "contact":case "donate":Support.Dialog(this,t.Key=="donate");break;
   }
  }catch(Exception ex){if(!closing)MessageBox.Show(this,ex.Message,"SoundFlip");}
 }
 [STAThread] static void Main(string[] args){
  bool first;
  using(var mutex=new System.Threading.Mutex(true,@"Local\G522Switch",out first)){
   if(!first){MessageBox.Show("SoundFlip or G522 Switch is running. Look in the system tray.","SoundFlip");return;}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   Application.Run(new SoundFlip(Array.IndexOf(args,"/tray")>=0));
  }
 }
}
