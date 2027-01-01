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
[assembly: AssemblyDescription("Automatic audio switching, two-headset sharing and local intercom for Windows")]
[assembly: AssemblyVersion("3.0.1.0")]
[assembly: AssemblyFileVersion("3.0.1.0")]

sealed class Tile:Button {
 public string Key;
 Action<Graphics,string,bool,bool> draw;
 public void RenderWith(Action<Graphics,string,bool,bool> render){draw=render;}
 bool hovering;
 public Tile(string key,Design d):this(key,Design.Areas[key],d.Widget){}
 public Tile(string key,Rectangle box,Action<Graphics,string,bool,bool> render){
  draw=render;Key=key;Bounds=box;Cursor=Cursors.Hand;
  FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
  BackColor=Design.Bg;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
 }
 protected override void OnMouseEnter(EventArgs e){hovering=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovering=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnPaint(PaintEventArgs e){draw(e.Graphics,Key,hovering,Focused&&ShowFocusCues);}
}
sealed partial class SoundFlip:Form {
 static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G522Switch"),
  configPath=Path.Combine(folder,"SoundFlip-Headsets.txt"),
  previousPath=Path.Combine(folder,"SoundFlip.txt"),legacyPath=Path.Combine(folder,"settings.txt"),
  micPath=Path.Combine(folder,"LocalMics.txt"),
  callPath=Path.Combine(folder,"CallPlayback.txt"),
  autoPath=Path.Combine(folder,"AutoShare.txt"),sharedPath=Path.Combine(folder,"Native.txt");
 const string runKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 readonly Design ui=new Design();
 Config C {get{return ui.cfg;}}
 readonly Router router=new Router();
 readonly Stability stability=new Stability();
 readonly Timer timer=new Timer{Interval=1000};
 readonly NotifyIcon tray=new NotifyIcon{Text="SoundFlip - Click to open, right-click for Exit"};
 readonly TrayLifetime lifetime;
 readonly ToolTip tip=new ToolTip{ShowAlways=true};
 readonly Dictionary<string,Tile> controls=new Dictionary<string,Tile>();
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
  Startup.Mark("Loading icons");
  try{Icon=LoadIcon(new Size(32,32));tray.Icon=LoadIcon(SystemInformation.SmallIconSize);}
  catch(Exception e){Startup.Warning("Using default icon",e);Icon=SystemIcons.Application;tray.Icon=SystemIcons.Application;}
  Startup.Mark("Building controls");
  foreach(var pair in Design.Areas){
   var tile=new Tile(pair.Key,ui);
   tile.Click+=delegate{HandleClick(tile);};controls.Add(pair.Key,tile);Controls.Add(tile);
  }
  lifetime=new TrayLifetime(delegate{stability.Note("Hidden to tray");Hide();},Close);
  tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Reopen();};
  tray.ContextMenuStrip=new ContextMenuStrip();
  tray.ContextMenuStrip.Items.Add("Open SoundFlip",null,delegate{Reopen();});
  SetupShared();SetupHome();
  tray.ContextMenuStrip.Items.Add("Diagnostic report…",null,delegate{if(!closing)ReportDialog.Show(stability);});
  tray.ContextMenuStrip.Items.Add("Exit",null,delegate{lifetime.Exit();});
  Resize+=delegate{if(ready&&tray.Visible&&WindowState==FormWindowState.Minimized)Hide();};
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   lifetime.OnClosing(e,ready&&tray.Visible);
  };
  FormClosed+=delegate{
   closing=true;timer.Stop();CloseShared();tray.Visible=false;
   timer.Dispose();tip.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();
  };
  timer.Tick+=delegate{Poll();};
  Shown+=delegate{
   Startup.Mark("Window shown");
   if(!quiet){Restore();Refresh();}
   // Paint Home and return to the message loop before reading settings.
   BeginInvoke(new Action(delegate{if(!closing)Init(quiet&&!opened);}));
  };
 }
 bool opened,firstPoll=true;
 internal void Reopen(){
  if(closing)return;
  stability.Note("Main window reopened");opened=true;Restore();
 }
 void Restore(){
  if(!Visible)Show();
  WindowState=FormWindowState.Normal;
  if(!Array.Exists(Screen.AllScreens,x=>x.WorkingArea.IntersectsWith(Bounds)))CenterToScreen();
  BringToFront();Activate();
 }
 protected override void OnPaint(PaintEventArgs e){if(sharingPage)shared.PaintScreen(e.Graphics);else ui.Frame(e.Graphics);}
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
   if(k=="shareApp"||k=="star"){
    help=k=="star"?"Open SoundFlip on GitHub to give it a star.":"Copy the SoundFlip GitHub link to the clipboard.";
    kv.Value.AccessibleDescription=help;
   }
   if(k=="profiles")help="Choose which headset to edit. All saved headsets are monitored.";
   if(k=="share")help="Share audio with a guest and mix two microphones.";
   if(k=="add")help="Add a headset without changing the others or your speakers.";
   if(k=="remove")help="Remove this headset from SoundFlip. Unlock it first.";
   if(k=="sensor")help="Choose USB to detect power, or Bluetooth or cable to follow Windows.";
   if(k=="auto")help+=C.Enabled?" is on. Click to pause.":" is off. Click to start.";
   tip.SetToolTip(kv.Value,help);
  }
  RefreshHome();Invalidate(true);
 }
 void Save(){
  try{C.Save(configPath);problemSaving=false;}
  catch(Exception e){stability.Problem("Profile save",e);problemSaving=true;Status("","");}
 }
 void Changed(){
  if(!rule.Enabled&&session==null)settings.Populate(C,inputs);
  generation++;router.Invalidate();ui.headState=router.State(C.Head);Save();Redraw();
  Status(C.Enabled?"Checking outputs":"Switching paused","Your device choices are saved.");
  if(ready&&!busy)Poll();
 }
 void SetStartup(bool on){
  if(on&&!Detector.Valid()){stability.Note("Cannot enable startup / helper verification failed");MessageBox.Show(this,"Cannot enable startup. Check the original HeadsetControl.exe file.","SoundFlip");return;}
  using(var key=Registry.CurrentUser.CreateSubKey(runKey)){
   string previous=key.GetValue("G522Switch") as string;
   if(!string.IsNullOrEmpty(previous)&&!StartupChoice.IsCurrent(previous,Application.ExecutablePath)){
    if(!on){ui.startup=false;return;}
    if(MessageBox.Show(this,"An existing startup entry points to another copy. Replace it with this copy?\n"+Application.ExecutablePath,"SoundFlip",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   }
   if(on)key.SetValue("G522Switch","\""+Application.ExecutablePath+"\" /tray");
   else key.DeleteValue("G522Switch",false);
   ui.startup=on;stability.Note(on?"Start with Windows enabled":"Start with Windows disabled");
  }
 }
 async void Init(bool quiet){
  try{
   Startup.Mark("Reading the saved profile");
   try{int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);}
   catch(Exception e){Startup.Warning("Default window style",e);}
   Directory.CreateDirectory(folder);
   string path=File.Exists(configPath)?configPath:File.Exists(previousPath)?previousPath:legacyPath;
   bool first=!File.Exists(path);
   if(!first)ui.cfg=Config.Load(File.ReadAllLines(path));
   Startup.Mark("Checking HeadsetControl");
   if(!Detector.Valid()){
    Startup.MissingHelper(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"HeadsetControl.exe")));
    lifetime.Exit();return;
   }
   Startup.Mark("HeadsetControl verified");
   Startup.Mark("Reading sign-in preference");
   try{
    using(var reg=Registry.CurrentUser.OpenSubKey(runKey))
     ui.startup=reg!=null&&StartupChoice.IsCurrent(reg.GetValue("G522Switch") as string,Application.ExecutablePath);
   }catch(Exception e){Startup.Warning("Cannot read Start with Windows",e);}
   Startup.Mark("Adding tray icon");
   try{tray.Visible=true;}catch(Exception e){Startup.Warning("Tray unavailable",e);}
   Redraw();
   Startup.Mark("Reading shared settings");
   LoadPreferences();
   // A detected receiver is not a user choice. Only use its mapping after
   // the user picks a headset, or when loading an existing local profile.
   if(!rule.Enabled||consent.Enabled){
    Startup.Mark("Listing Windows audio inputs");
    var scan=Task.Run(()=>StartupDevices.ReadInputs());
    var completed=await Task.WhenAny(scan,Task.Delay(3500));
    if(closing||IsDisposed)return;
    if(completed==scan){
     inputs=await scan;
    }else Startup.Mark("Initial discovery delayed. Continuing with saved devices");
   }
   SetupPreferences();
   UpdateTray();ready=true;Redraw();
   if(!first&&path!=configPath)Save();
   if(quiet&&!opened&&C.Enabled&&tray.Visible)Hide();
   Startup.Mark(Visible?"Home ready":"Running in the tray");
   Poll();
  }catch(Exception e){
   if(closing)return;
   Startup.Fail(e);lifetime.Exit();
  }
 }
 async Task<List<Receiver>> Scan(){
  if(ui.scanning||closing)return null;
  var edited=C.Head;int tick=generation;
  ui.scanning=true;controls["sensor"].Invalidate();
  try{
   var found=await Task.Run(()=>Detector.Discover());
   return !closing&&Visible&&C.Head==edited&&generation==tick?found:null;
  }finally{if(!closing){ui.scanning=false;controls["sensor"].Invalidate();}}
 }
 static string ShortName(Headset h){
  string name=h.DisplayName;
  if(string.IsNullOrWhiteSpace(name))return "Headset";
  return name.Length>27?name.Substring(0,26)+"…":name;
 }
 void RoutePlayback(string id){
  ui.callIssue=false;
  Audio.Set(id,ui.includeCalls,e=>{
   ui.callIssue=true;
   stability.Problem("Communications playback change",e);
  });
  stability.Route(C,settings,id);
 }
 async void Poll(){
  if(!ready||closing||busy)return;
  busy=true;timer.Stop();timer.Interval=1000;int tick=generation;
  try{
   long began=runTime.ElapsedMilliseconds;
   var sensors=new List<string>();
   if(C.Pair)foreach(var h in C.Heads)if(h.Sensor!="")sensors.Add(h.Sensor);
   var raw=sensors.Count==0?new Dictionary<string,string>():
    await Task.Run(()=>Detector.ProbeAll(sensors));
   if(closing||generation!=tick)return;
   if(firstPoll)Startup.Mark("Reading Windows playback outputs");
   bool readMics=consent.Enabled;
   var snapshot=await Task.Run(()=>StartupDevices.Poll(readMics));
   if(closing||generation!=tick)return;
   var outputs=snapshot.Outputs;
   if(readMics)inputs=snapshot.Inputs;
   if(snapshot.InputFailure!=null)stability.Problem("Microphone inventory",snapshot.InputFailure);
   string oldSpeaker=C.Speakers.Name;
   var oldNames=C.Heads.ConvertAll(h=>h.Name);
   // Decide about sharing before writing the normal output. In particular,
   // do not first send the song to G935 on the scan that should start both.
   string requested=null;
   string state=router.Evaluate(C,outputs,raw,id=>requested=id);
   stability.ObserveDefaults(C,settings,snapshot.ConsoleOutput,snapshot.MediaOutput,snapshot.CallOutput);
   stability.Scan(C,settings,router,raw,outputs,runTime.ElapsedMilliseconds-began);
   ui.hasSpeakers=outputs.ContainsKey(C.Speakers.Id);
   UpdateShared(true);ScanAutomatic();
   stability.Settings(C,settings,ui.startup,rule.Enabled,consent.Enabled,ui.hasSpeakers,problemSaving,ui.includeCalls);
   if(session==null&&requested!=null)RoutePlayback(requested);
   else if(ui.includeCalls&&C.Enabled&&state!="checking"&&state!="unknown"&&!router.Confirming){
    // Inform the user if the two defaults differ. Never fight an explicit
    // Windows selection by writing the same preference every second.
    ui.callIssue=!String.IsNullOrEmpty(snapshot.MediaOutput)&&!Config.Same(snapshot.MediaOutput,snapshot.CallOutput);
   }
   RefreshHome();
   bool renamed=oldSpeaker!=C.Speakers.Name;
   for(int i=0;i<C.Heads.Count;i++)if(oldNames[i]!=C.Heads[i].Name)renamed=true;
   if(renamed){Save();Redraw();}
   if(router.Confirming)timer.Interval=router.CheckingG935?750:150;
   string selected=router.State(C.Head);
   if(selected!=ui.headState){ui.headState=selected;controls["head"].Invalidate();}
   if(firstPoll){firstPoll=false;Startup.Mark("First audio check finished");}
   if(SharingStatus())return;
   if(C.Enabled&&router.CheckingG935&&(router.Active==null||Config.Same(router.Active.Sensor,Detector.G935))){
    Status("Checking G935 power","Waiting for confirmation before switching to speakers.");return;
   }
   string detail=ShortName(C.Head)+"  ·  "+selected;
   switch(state){
    case "setup":
     if(ui.home&&C.Head.Id==""&&C.Speakers.Id=="")Status(Design.SetupTitle,Design.SetupHint);
     else if(C.Head.Id=="")Status("Add your headphones",ui.home?"Click Choose headset under MAIN.":"Click + Add headset and choose your headphones.");
     else Status("Choose your speakers","Choose the speakers to use when all headsets are off.");
     break;
    case "unknown":Status(C.Enabled?"Checking connections":"Switching paused",
     "Waiting for a receiver. Your choices are saved.");break;
    case "checking":Status(C.Enabled?"Checking connections":"Switching paused",detail);break;
    case "testOn":case "testOff":
     Status("Switching paused","Turn on Auto switch when you’re ready.");break;
    case "waitSpeakers":case "waitHead":Status("Automatic switching","Your saved outputs will be kept.");break;
    case "head":
     if(router.Active.Sensor==""&&Detector.ForEndpoint(router.Active.Name)!=null){
      Status(ShortName(router.Active)+" active","Choose USB under Headset detection to detect power.");break;
     }
     if(rule.Enabled){
      Status(ShortName(router.Active)+" active","Auto share is ready. Turn on the other headset to share.");
      break;
     }
     Status(ShortName(router.Active)+" active",C.Heads.Count==1?
     "Switching to your speakers when the headset turns off.":
     router.Connected+" of "+C.Heads.Count+" headsets connected. The last one turned on has priority.");break;
    case "speakers":Status("Speakers active",rule.Enabled?"Auto share is ready. Turn on both headsets to share.":C.Heads.Count==1?
     "Switching to your headphones when they connect.":"All saved headsets are off. Turn one on to switch.");break;
   }
  }catch(Exception e){
   if(firstPoll){firstPoll=false;Startup.Warning("First audio check failed, retrying",e);}
   stability.Problem("Playback scan or output change",e);
   if(session!=null)router.Reset();else router.Invalidate();
   if(!closing){
    UpdateShared(false);
    if(autoSession)StopShared();
    RefreshHome();
   }
   if(!closing)Status("Windows audio is starting","Your selections are saved. Retrying automatically.");
  }finally{
   busy=false;
   if(!closing){if(tick!=generation)timer.Interval=50;timer.Start();}
  }
 }
 ContextMenuStrip MenuFor(){
  var menu=new ContextMenuStrip{Font=new Font("Segoe UI",10),ShowCheckMargin=true,ShowImageMargin=false,ShowItemToolTips=true};
  menu.Closed+=delegate{if(!closing)BeginInvoke(new Action(menu.Dispose));};return menu;
 }
 static void Entry(ContextMenuStrip menu,string name,bool selected,Action callback){
  var row=new ToolStripMenuItem(name.Replace("&","&&")){Checked=selected,Enabled=callback!=null};
  if(callback!=null)row.Click+=delegate{callback();};menu.Items.Add(row);
 }
 void ProfilesMenu(){
  var menu=MenuFor();
  for(int i=0;i<C.Heads.Count;i++){
   int index=i;
   var head=C.Heads[index];
   string label=head.Name!=""?head.FriendlyName:"Choose headphones";
   Entry(menu,(index+1)+".  "+label+"   ·   "+router.State(head),C.Selected==index,delegate{
    if(index>=C.Heads.Count||C.Heads[index]!=head)return;
    C.Selected=index;ui.headState=router.State(head);
    Save();Redraw();
   });
  }
  menu.Show(controls["profiles"],new Point(0,40));
 }
 void RemoveHead(){
  if(C.Head.Id=="")return;
  if(C.Head.Locked){
   tip.Show("Unlock these headphones before removing them.",controls["remove"],-200,43,2400);return;
  }
  if(MessageBox.Show(this,"Remove "+C.Head.Name+" from SoundFlip?\nYour speakers and other headsets will be kept.",
     "Remove headset",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes
     &&C.RemoveSelected())Changed();
 }
 // A known model takes one click. For an unfamiliar name with unused USB
 // receivers, ask before saving so a dongle cannot silently win priority.
 async void PickHead(string id,string label,bool add,Tile origin){
  if(closing||ui.scanning)return;
  try{
   Action<Receiver> commit=rx=>{
    if(rule.Enabled||session!=null||closing)return;
    if(!C.ChooseHead(id,label,add,rx)){
     MessageBox.Show(this,"This output or USB receiver is already in use. Choose a different headset.","SoundFlip");return;
    }
    if(ui.home&&origin!=null){
     int slot=origin.Key=="first"?0:1;
     settings.Select(slot,C.Head,inputs);SaveShared();
    }
    Changed();
   };
   if(Detector.ForEndpoint(label)!=null){commit(null);return;}
   var found=await Scan();
   if(found==null)return;
   var available=C.AvailableReceivers(found,add);
   if(available.Count==0){commit(null);return;}
   var anchor=origin??controls[add?"add":"head"];
   var menu=MenuFor();
   Entry(menu,"How does this headset connect?",false,null);
   foreach(var receiver in available){
    Receiver rx=receiver;
    Entry(menu,"USB receiver  ·  "+rx.Name,false,delegate{commit(rx);});
   }
   Entry(menu,"Bluetooth or cable",false,delegate{commit(null);});
   menu.Show(anchor,new Point(0,anchor.Height));
  }catch(Exception e){stability.Problem("Headset selection",e);if(!closing)MessageBox.Show(this,e.Message,"SoundFlip");}
 }
 async Task SensorMenu(){
  if(C.Head.Id==""){OutputMenu(true);return;}
  var head=C.Head;
  var found=await Scan();
  if(found==null)return;
  var menu=MenuFor();
  var available=C.AvailableReceivers(found,false);
  var recommended=Detector.ForEndpoint(head.Name);
  if(recommended!=null&&!C.SensorTaken(recommended.Id,head)){
   available.RemoveAll(x=>Config.Same(x.Id,recommended.Id));
   available.Insert(0,recommended);
  }
  foreach(var receiver in available){
   Receiver rx=receiver;
   string label="USB receiver  ·  "+rx.Name;
   if(recommended!=null&&Config.Same(rx.Id,recommended.Id))label+="  (recommended)";
   Entry(menu,label,Config.Same(head.Sensor,rx.Id),delegate{
    if(Config.Same(head.Sensor,rx.Id)||C.SensorTaken(rx.Id,head))return;
    head.SetReceiver(rx);Changed();
   });
  }
  if(head.Sensor!=""&&!available.Exists(x=>Config.Same(x.Id,head.Sensor)))
   Entry(menu,"Saved USB receiver  ·  "+head.SensorName,true,null);
  Entry(menu,"Bluetooth or cable  ·  Windows",head.Sensor=="",delegate{
   if(head.Sensor=="")return;
   head.SetReceiver(null);Changed();
  });
  menu.Items.Add(new ToolStripSeparator());
  Entry(menu,"Scan USB receivers again",false,delegate{HandleClick(controls["sensor"]);});
  menu.Show(controls["sensor"],new Point(0,controls["sensor"].Height));
 }
 void OutputMenu(bool head,bool add=false,Tile origin=null){
  Choice chosen=head?C.Head:C.Speakers;
  string tile=add?"add":head?"head":"speakers";
  Tile anchor=origin??controls[tile];
  if(!add&&chosen.Locked){tip.Show("Open Devices and unlock this output to edit it.",anchor,15,53,2300);return;}
  var outputs=Audio.Scan();var menu=MenuFor();
  var known=new Dictionary<string,Receiver>();
  var ordered=new List<string>();
  if(head)foreach(var d in outputs){
   var rx=Detector.ForEndpoint(d.Value);
   if(rx!=null){known.Add(d.Key,rx);ordered.Add(d.Key);}
  }
  foreach(var id in outputs.Keys)if(!known.ContainsKey(id))ordered.Add(id);
  foreach(var output in ordered){
   string id=output,label=outputs[id],display=label;
   bool current=!add&&Config.Same(chosen.Id,id);
   Receiver match;
   if(known.TryGetValue(id,out match)){
    // Some gaming headsets have distinct chat and game endpoints. Only
    // shorten a unique endpoint. Keep the Windows name available on hover.
    int matches=0;
    foreach(var rx in known.Values)if(Config.Same(rx.Id,match.Id))matches++;
    if(matches==1)display=match.Name;
   }
   if(!current&&(C.Taken(id,add?null:chosen)||(match!=null&&C.SensorTaken(match.Id,add?null:C.Head)))){
    if(!add)Entry(menu,display+" (already selected)",false,null);
    continue;
   }
   Entry(menu,display,current,delegate{
    if(current)return;
    if(head){PickHead(id,label,add,origin);return;}
    if(!chosen.Choose(id,label))return;
    C.Enabled=false;
    Changed();
   });
   if(display!=label)menu.Items[menu.Items.Count-1].ToolTipText=label;
  }
  if(menu.Items.Count==0)Entry(menu,add?"Connect another headset first":"Connect an audio device to choose it",false,null);
  menu.Show(anchor,new Point(0,anchor.Height));
 }
 async void HandleClick(Tile t){
  if(!ready||closing||(ui.scanning&&t.Key!="auto"))return;
  try{
   if(!Design.Footer(t.Key)&&t.Key!="auto"&&t.Key!="profiles"&&!DevicesEditable())return;
   switch(t.Key){
    case "share":OpenShared();break;
    case "shareApp":
     if(Support.CopyProjectLink(Clipboard.SetText))
      tip.Show("SoundFlip link copied. Paste it with Ctrl+V.",t,-90,-36,2600);
     else Support.ShowProjectLink(this,"Could not copy the link. Press Ctrl+C to try again.");
     break;
    case "star":
     try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Support.ProjectUrl){UseShellExecute=true});}
     catch(Exception){Support.ShowProjectLink(this,"Could not open a browser. Copy the link with Ctrl+C.");}
     break;
    case "profiles":ProfilesMenu();break;
    case "add":OutputMenu(true,true);break;
    case "remove":RemoveHead();break;
    case "head":case "speakers":OutputMenu(t.Key=="head");break;
    case "hlock":case "slock":
     var o=t.Key=="hlock"?C.Head:C.Speakers;
     if(o.Id==""){OutputMenu(t.Key=="hlock");return;}
     o.Locked=!o.Locked;Save();Redraw();break;
    case "sensor":await SensorMenu();break;
    case "auto":ToggleSwitching();break;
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
  }catch(Exception ex){stability.Problem("Device or settings action",ex);if(!closing)MessageBox.Show(this,ex.Message,"SoundFlip");}
 }
}
