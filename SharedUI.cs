// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

sealed partial class SoundFlip {
 readonly Dictionary<string,Tile> sharedTiles=new Dictionary<string,Tile>();
 readonly Timer sharedTimer=new Timer{Interval=90};
 ToolStripItem muteItem,stopItem;
 SharedSession session;
 SharedDesign shared;
 SharedSettings settings;
 IDictionary<string,string> inputs=new Dictionary<string,string>();
 bool sharingPage,saveWarned;
 readonly int[] lastGain={100,100};
 int lastDuck=30;

 void SetupShared(){
  settings=new SharedSettings();shared=new SharedDesign(settings);
  foreach(var item in SharedDesign.Buttons){
   string key=item.Key;
   var tile=new Tile(key,item.Value,shared.PaintButton){Visible=false};
   if(key=="duck"){
    bool dragging=false;
    tile.AccessibleRole=AccessibleRole.Slider;
    tile.MouseDown+=delegate(object sender,MouseEventArgs e){
     if(e.Button!=MouseButtons.Left)return;
     dragging=SharedDesign.DuckTrack(e.X);
     if(dragging)MoveDuck(SharedDesign.DuckAt(e.X));else ToggleDuck();
    };
    tile.MouseMove+=delegate(object sender,MouseEventArgs e){
     if(dragging&&e.Button==MouseButtons.Left)MoveDuck(SharedDesign.DuckAt(e.X));
    };
    tile.MouseUp+=delegate(object sender,MouseEventArgs e){
     if(e.Button==MouseButtons.Left){dragging=false;SaveShared();}
    };
    tile.PreviewKeyDown+=delegate(object sender,PreviewKeyDownEventArgs e){
     if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right||e.KeyCode==Keys.Home||e.KeyCode==Keys.End)e.IsInputKey=true;
    };
    tile.KeyDown+=delegate(object sender,KeyEventArgs e){
     if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)MoveDuck(settings.Duck+(e.KeyCode==Keys.Left?-5:5));
     else if(e.KeyCode==Keys.Home||e.KeyCode==Keys.End)MoveDuck(e.KeyCode==Keys.Home?0:100);
    };
    tile.KeyUp+=delegate(object sender,KeyEventArgs e){
     if(e.KeyCode==Keys.Space)ToggleDuck();
     else if(e.KeyCode!=Keys.Left&&e.KeyCode!=Keys.Right&&e.KeyCode!=Keys.Home&&e.KeyCode!=Keys.End)return;
     SaveShared();
    };
   }else if(key.StartsWith("vol")||key.StartsWith("gain")){
    bool gain=key.StartsWith("gain");int max=gain?150:100;
    int slot=SharedDesign.Slot(key);
    tile.MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)MoveLevel(slot,gain,SharedDesign.VolumeAt(e.X,max));};
    tile.MouseMove+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)MoveLevel(slot,gain,SharedDesign.VolumeAt(e.X,max));};
    tile.PreviewKeyDown+=delegate(object sender,PreviewKeyDownEventArgs e){
     if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)e.IsInputKey=true;
    };
    tile.KeyDown+=delegate(object sender,KeyEventArgs e){
     if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)MoveLevel(slot,gain,(gain?settings.Gain:settings.Volume)[slot]+(e.KeyCode==Keys.Left?-5:5));
    };
    tile.MouseUp+=delegate{SaveShared();};tile.KeyUp+=delegate{SaveShared();};
   }else tile.Click+=delegate{OnSharedButton(key);};
   sharedTiles.Add(key,tile);Controls.Add(tile);
  }
  muteItem=tray.ContextMenuStrip.Items.Add("Mute both mics",null,delegate{MuteBoth();});
  stopItem=tray.ContextMenuStrip.Items.Add("Stop sharing",null,delegate{StopFromTray();});
  muteItem.Visible=stopItem.Visible=false;
  sharedTimer.Tick+=delegate{ObserveSession();};
 }
 void OpenShared(){
  if(session==null&&!rule.Enabled){
   inputs=Audio.Scan(1);settings.Populate(C,inputs);
  }
  ShowPage(true,true);UpdateShared(false);
  sharedTiles["guide"].Focus();
 }
 void OpenStandard(){
  if(session==null)settings.Disarm();
  SaveShared();ShowPage(true,false);Redraw();
  controls["share"].Focus();
 }
 void SaveShared(){
  try{settings.Save(sharedPath);saveWarned=false;}
  catch(Exception e){
   stability.Problem("Shared preferences save",e);
   if(!saveWarned&&!closing){saveWarned=true;MessageBox.Show(this,e.Message,"Shared settings could not be saved");}
  }
 }
 void MoveLevel(int slot,bool gain,int volume){
  var values=gain?settings.Gain:settings.Volume;
  volume=Math.Min(gain?150:100,Math.Max(0,volume));
  if(values[slot]==volume)return;
  values[slot]=volume;UpdateShared(false);
 }
 void MoveDuck(int percent){
  percent=Math.Min(100,Math.Max(0,percent));
  if(settings.Duck==percent)return;
  settings.Duck=percent;UpdateShared(false);
 }
 void ToggleDuck(){
  if(settings.Duck>0)lastDuck=settings.Duck;
  MoveDuck(settings.Duck>0?0:lastDuck);
 }
 void UpdateShared(bool fromPoll){
  if(closing)return;
  if(fromPoll&&consent.Enabled){
   if(!rule.Enabled||!consent.Matches(settings,C)){
    MicsOff();return;
   }
  }
  shared.ValidPair=settings.GetHead(C,0)!=null&&settings.GetHead(C,1)!=null&&C.Pair;
  for(int i=0;i<2;i++){
   var h=settings.GetHead(C,i);
   shared.Issues[i]=session==null?"":(i==0?session.FirstIssue:session.SecondIssue);
   shared.Power[i]=h==null?"—":router.State(h);
   shared.Phones[i]=h==null?"Select headset":h.FriendlyName.Replace(" LIGHTSPEED","");
   string name;
   if(settings.Mics[i]=="")name="Choose mic";
   else if(!inputs.TryGetValue(settings.Mics[i],out name))name="Mic offline";
   else{
    var model=Detector.ForEndpoint(name);
    if(model!=null)name=model.Name.Replace("Logitech ","").Replace(" LIGHTSPEED","")+" microphone";
   }
   shared.Mics[i]=name;
  }
  if(fromPoll&&consent.Enabled&&!shared.Stopping)
   consent.Apply(settings,shared.Power[0],shared.Power[1],inputs);
  if(session!=null&&!session.Done&&!shared.Stopping){
   var first=settings.GetHead(C,0);var second=settings.GetHead(C,1);
   bool extended=router.CanExtend(first,second,!autoSession);
   bool hold=router.CanHold(first,second);
   bool g935=hold&&((shared.Power[0]=="Checking"&&Config.Same(first.Sensor,Detector.G935))||
                   (shared.Power[1]=="Checking"&&Config.Same(second.Sensor,Detector.G935)));
   bool approved=g935&&autoSession&&consent.CanContinue(settings,C,inputs);
   session.Update(new SharedLevels(settings,shared.Power[0],shared.Power[1],
    hold,extended,approved),fromPoll);
  }
  shared.Holding=session!=null&&!shared.Stopping&&session.Holding;
  shared.Continuing=shared.Holding?session.ContinuingMics:0;
  if(!sharingPage)return;
  foreach(var item in sharedTiles){
   string k=item.Key;int i=SharedDesign.Slot(k);
   var tile=item.Value;string label=shared.Label(k),help=label;
   if(rule.Enabled&&k=="guest")help="Auto share copies the main output to the guest headset.";
   else if(k.StartsWith("phone")||k.StartsWith("micDevice")){
    var h=settings.GetHead(C,i);
    if(k.StartsWith("phone")&&h!=null)help=h.Name;
    if(k.StartsWith("micDevice")&&inputs.ContainsKey(settings.Mics[i]))help=inputs[settings.Mics[i]];
    if(shared.Automatic)help+=". Turn off Auto share to change devices.";
    else if(shared.Busy)help+=". Stop sharing to change devices.";
    tile.Cursor=shared.Busy||shared.Automatic?Cursors.Default:Cursors.Hand;
   }else if(k.StartsWith("mic"))help=shared.Issues[i]!=""?shared.Issues[i]:shared.AutoMics?"Click to mute or unmute this microphone.":"Mic off, always on or voice activated. The meter shows the incoming signal.";
   else if(k=="talk")help="Hear each other locally without a call app.";
   else if(k=="duck")help="Local speech detection on both enabled mics. Drag to set how much to lower PC audio. Click the label to toggle.";
   else if(k=="guest")help=shared.Active?"Click for audio details. IN shows captured sound. OUT shows audio sent to the guest.":"Choose all sound, the main headset, one playing app or just your partner.";
   else if(k=="send")help=settings.Voice==null?"Select a separate Windows recording path for both voices.":
    settings.Voice.Source+" → "+settings.Voice.Label+". During sharing, click to turn the combined feed on or off.";
   else if(k.StartsWith("vol"))help=i==0?"Guest voice in the main headset. Windows controls PC audio.":"All sound in the guest headset.";
   else if(k.StartsWith("gain"))help="Mic volume for local talk and voice chat. Click, drag or press the arrow keys.";
   if(tile.AccessibleName!=label)tile.AccessibleName=label;
   if(tip.GetToolTip(tile)!=help)tip.SetToolTip(tile,help);
  }
  Invalidate(true);
 }
 void ChooseSharedDevice(string key,int i,bool mic){
  if(shared.Busy)return;
  inputs=Audio.Scan(1);
  var menu=MenuFor();
  if(mic){
   Entry(menu,"No microphone  ·  Listen only",settings.Mics[i]=="",delegate{
    settings.Mics[i]="";settings.Mic[i]=false;SaveShared();UpdateShared(false);
   });
   foreach(var p in inputs){
    string id=p.Key;
    if(Config.Same(id,settings.Mics[1-i])||SharedSettings.Virtual(p.Value))continue;
    Entry(menu,p.Value,Config.Same(id,settings.Mics[i]),delegate{
     settings.Mics[i]=id;settings.Mic[i]=false;SaveShared();UpdateShared(false);
    });
   }
  }else{
   foreach(var h in C.Heads){
    var head=h;
    if(head.Id==""||SharedSettings.Virtual(head.Name))continue;
    if(Config.Same(head.Id,settings.Phones[1-i])){
     Entry(menu,"Swap headsets",false,delegate{
      Array.Reverse(settings.Phones);Array.Reverse(settings.Mics);Array.Reverse(settings.Gain);settings.Disarm();
      SaveShared();UpdateShared(false);
     });continue;
    }
    Entry(menu,head.FriendlyName,Config.Same(head.Id,settings.Phones[i]),delegate{
     if(!Config.Same(head.Id,settings.Phones[i]))settings.Select(i,head,inputs);
     SaveShared();UpdateShared(false);
    });
   }
   Entry(menu,"Manage headsets in Devices",false,delegate{OpenStandard();ShowPage(false,false);});
  }
  menu.Show(sharedTiles[key],new Point(0,sharedTiles[key].Height));
 }
 void Guide(){
  const string duckHelp="Try 30% under Lower PC sound while talking. Speech is detected locally. Background voices can also trigger it. Drag to 0% to turn it off.";
  if(rule.Enabled){
   MessageBox.Show(this,
    "Leave Auto share on and set your player to the Windows default output.\n\n"+
    "Both on   ·   Play the same audio on both headsets. Adjust guest volume here.\n"+
    "One on   ·   Play only on that headset.\nBoth off   ·   Play on your speakers.\n\n"+
    "Keep Start with Windows checked on Home to resume after sign-in. Close the window to keep SoundFlip running by the clock.\n\n"+
    "For local conversation, select Auto mics on Home once. Both mics open when both headsets are on. Mute both mics to forget this choice. You can also disable Auto mics in the tray.\n\n"+duckHelp,
    "Auto share setup",MessageBoxButtons.OK,MessageBoxIcon.Information);
   return;
  }
  MessageBox.Show(this,
   "1. Choose both headsets on Home. Keep both receivers plugged in. Choose the matching microphones here. Start with low volume.\n\n"+
   "2. For music, try All PC sound or Mirror main headset. Set your player to Windows default. Mirroring supports two-way talk. Choose Partner only to talk without sharing PC sound.\n\n"+
   "3. Turn on Hear each other for local talk. Select Mic on or Voice on both headsets, then Start sharing. Muting here affects only SoundFlip. "+duckHelp+"\n\n"+
   "4. For one combined input in Discord, Steam, a game or WhatsApp, choose an unused output and its matching recording input under Voice chat. Start sharing to test it. Use the tested recording input in the call app.\n\n"+
   "No suitable input? Local listening and conversation still work. SoundFlip does not install a virtual device. See README.txt for details.",
   "Shared mode setup",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 void Popup(string key,ContextMenuStrip menu){
  menu.Show(sharedTiles[key],new Point(0,sharedTiles[key].Height));
 }
 void MicMenu(int slot){
  var menu=MenuFor();
  string[] names={"Mic off","Mic on  ·  Continuous","Voice  ·  Sound activated"};
  for(int mode=0;mode<3;mode++){
   int selected=mode;
   Entry(menu,names[mode],mode==(!settings.Mic[slot]?0:settings.Auto[slot]?2:1),delegate{
    if(closing||shared.Stopping)return;
    settings.Mic[slot]=selected!=0;settings.Auto[slot]=selected==2;
    UpdateShared(false);
   });
  }
  Popup("mic"+slot,menu);
 }
 void GuestMenu(){
  if(shared.Active&&session!=null){
   string route=shared.MirrorMode?SharedSettings.MirrorName:settings.GuestName;
   string info="Guest audio  ·  "+route+"\nMain  ·  "+shared.Phones[0]+"\nGuest  ·  "+shared.Phones[1]+"\n\n";
   if(settings.GuestPid==SharedSettings.PartnerOnly)
    info+="For a local two-way conversation, turn on Hear each other and both microphones. No PC sound is copied.";
   else{
    info+="IN measures captured PC sound. OUT measures samples sent to the guest, including local voice. These meters cannot check physical headset volume.\n\n";
    if(shared.MirrorMode)
     info+="Play sound through Windows default or the main headset. Restart playback if IN is silent. Echo reduction may briefly lower the guest’s music during speech. Choose Partner only for voice without PC audio.";
    else info+="If IN stays silent, try playing audio again. To copy the main output directly, stop sharing and choose Mirror main headset.";
    if(session.CaptureNote!="")info+="\n\nWindows app capture was unavailable. SoundFlip switched to the main output.\n"+session.CaptureNote;
   }
   MessageBox.Show(this,info,"Audio details",MessageBoxButtons.OK,MessageBoxIcon.Information);
   return;
  }
  if(shared.Busy)return;
  SortedDictionary<int,string> sources;
  try{sources=ProcessAudio.Sources();}catch(Exception e){stability.Problem("App audio sources",e);sources=new SortedDictionary<int,string>();}
  var menu=MenuFor();
  Entry(menu,"All PC sound",settings.GuestPid==0,delegate{
   settings.GuestPid=0;settings.GuestStarted=0;settings.GuestName="All PC sound";UpdateShared(false);
  });
  Entry(menu,SharedSettings.MirrorName,settings.GuestPid==SharedSettings.MirrorMain,delegate{
   settings.GuestPid=SharedSettings.MirrorMain;settings.GuestStarted=0;settings.GuestName=SharedSettings.MirrorName;UpdateShared(false);
  });
  Entry(menu,"Partner only  ·  Two-way talk",settings.GuestPid==SharedSettings.PartnerOnly,delegate{
   settings.GuestPid=SharedSettings.PartnerOnly;settings.GuestStarted=0;settings.GuestName="Partner only";UpdateShared(false);
  });
  menu.Items.Add(new ToolStripSeparator());
  Entry(menu,"Play audio in an app to list it here",false,null);
  foreach(var item in sources){
   int pid=item.Key;long stamp;string name=item.Value;
   try{using(var proc=Process.GetProcessById(pid)){
    if(proc.HasExited||!Config.Same(proc.ProcessName,name))continue;
    stamp=proc.StartTime.ToUniversalTime().Ticks;
   }}catch(Exception){continue;}
   Entry(menu,name+"  ·  "+pid,settings.GuestPid==pid&&settings.GuestStarted==stamp,delegate{
    settings.GuestPid=pid;settings.GuestStarted=stamp;settings.GuestName=name+"  ·  "+pid;UpdateShared(false);
   });
  }
  Popup("guest",menu);
 }
 void VoiceMenu(){
  if(shared.Busy){
   if(shared.Active&&settings.Voice!=null){settings.SendVoice=!settings.SendVoice;UpdateShared(false);}
   else tip.Show("Stop sharing to choose a voice input.",sharedTiles["send"],10,-25,2200);
   return;
  }
  var outputs=Audio.Scan();inputs=Audio.Scan(1);
  var list=Bridge.Find(settings,C.Speakers.Id,outputs,inputs);
  bool hasReturn=false;
  foreach(string label in inputs.Values)if(Bridge.IsReturn(label))hasReturn=true;
  for(int role=0;role<3;role++){
   string standard=Audio.Default(role);
   list.RemoveAll(x=>Config.Same(x.Output,standard)||C.Taken(x.Output,null));
  }
  var menu=MenuFor();
  Entry(menu,"Local only  ·  Keep app microphones separate",settings.Voice==null,delegate{
   settings.Voice=null;settings.SendVoice=settings.UseWindowsMic=false;UpdateShared(false);
  });
  menu.Items.Add(new ToolStripSeparator());
  Entry(menu,list.Count==0?"No spare output and recording input found":"Recording input  ←  Dedicated playback",false,null);
  if(list.Count==0)Entry(menu,hasReturn?"Check that the sound card has an active, unused output":"Look for disabled recording devices in Windows",false,null);
  foreach(var item in list){
   Bridge route=item;
   Entry(menu,route.Label+"  ←  "+route.Source,settings.Voice!=null&&settings.Voice.Input==route.Input&&settings.Voice.Output==route.Output,delegate{
    settings.Voice=route;settings.UseWindowsMic=settings.SendVoice=false;UpdateShared(false);
   });
  }
  Entry(menu,"Find Stereo Mix in Windows…",false,delegate{
   if(MessageBox.Show(this,
     "In Recording, right-click the list and choose Show Disabled Devices. If Stereo Mix is available, enable it. Its matching playback output must be active, unused and separate from your speakers and headsets.\n\n"+
     "If your sound card has no such input, keep Local only. Line In requires a physical cable. Open Windows sound settings?",
     "One shared microphone",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes){
    try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"control.exe"),"mmsys.cpl,,1"){UseShellExecute=false});}
    catch(Exception ex){MessageBox.Show(this,ex.Message,"Windows Sound");}
   }
  });
  Popup("send",menu);
 }
 void OnSharedButton(string k){
  if(closing||!sharingPage)return;
  try{
   int i=SharedDesign.Slot(k);
   if(k=="guide"){OpenStandard();return;}
   if(rule.Enabled){
    if(k=="primary"){
     if(consent.Enabled)MicsOff();
     else{AutoOff();Changed();}
    }else if(shared.AutoMics&&(k=="mic0"||k=="mic1")){
     int gain=settings.Gain[i];if(gain>0)lastGain[i]=gain;
     MoveLevel(i,true,gain>0?0:lastGain[i]);SaveShared();
    }
    else if(k=="second")Guide();
    else if(k=="guest"&&shared.Active)GuestMenu();
    return;
   }
   if(k=="primary"){if(session!=null)StopShared();else StartShared();return;}
   if(k=="second"){if(session!=null)MuteBoth();else Guide();return;}
   if(shared.Stopping)return;
   if(k.StartsWith("phone")||k.StartsWith("micDevice")){ChooseSharedDevice(k,i,k.StartsWith("micDevice"));return;}
   if(k.StartsWith("mic")){
    if(settings.Mics[i]==""||!inputs.ContainsKey(settings.Mics[i])){
     if(shared.Busy)MessageBox.Show(this,"Stop sharing and select a microphone first.","Shared mode");
     else ChooseSharedDevice("micDevice"+i,i,true);
     return;
    }
    MicMenu(i);return;
   }
   if(k=="guest"){GuestMenu();return;}
   if(k=="send"){VoiceMenu();return;}
   if(k=="talk")settings.Talk=!settings.Talk;
   UpdateShared(false);SaveShared();
  }catch(Exception e){stability.Problem("Sharing controls",e);MessageBox.Show(this,e.Message,"Shared mode");}
 }
 void StartShared(){
  string reason=settings.Validate(C);
  if(reason!=null){MessageBox.Show(this,reason,"Shared mode");return;}
  inputs=Audio.Scan(1);
  for(int i=0;i<2;i++)if(settings.Mic[i]&&!inputs.ContainsKey(settings.Mics[i])){
   UpdateShared(false);MessageBox.Show(this,"Select a connected microphone or choose Listen only.","Shared mode");return;
  }
  settings.UseWindowsMic=settings.SendVoice=false;
  string message="Guest audio  ·  "+settings.GuestName+"\nMain  ·  "+settings.MicState(0)+"      Guest  ·  "+settings.MicState(1)+"\n\n"+
   "Windows playback will use the main headset. If both turn off, calls can play on speakers. Enabled mics resume when their headsets turn on. X hides this window and keeps sharing.\n\n";
  if(settings.GuestPid==SharedSettings.MirrorMain)message+="Mirroring supports two-way talk. The guest may hear a brief dip in music while speaking.\n\n";
  if(settings.GuestPid==0)message+="If Windows cannot share all PC sound, SoundFlip will mirror the main headset with echo reduction.\n\n";
  if(settings.Voice!=null){
   message+="Close calls and recording apps. A quiet test tone will play on the output below. Keep audible speakers and other audio off this output. Other sounds played there may enter your call.\n\n"+
     settings.Voice.Source+"  →  "+settings.Voice.Label+"\n\nTest this route and send enabled microphones if it passes?";
  }else message+="Local only. Call apps can still use their own microphones. Start sharing at low volume?";
  if(MessageBox.Show(this,message,"Start shared mode",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  if(settings.Voice!=null){
   var choice=MessageBox.Show(this,"Temporarily use the combined microphone as the default Windows input for all apps, including calls?\n\n"+
    settings.Voice.Label+"\n\nYes  ·  Use this input until sharing stops.\nNo  ·  Select it yourself in your call app.\nCancel  ·  Do not start sharing.",
    "Windows microphone",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
   if(choice==DialogResult.Cancel)return;
   settings.UseWindowsMic=choice==DialogResult.Yes;settings.SendVoice=true;
  }
  SaveShared();
  generation++;router.Invalidate();
  StartWorker(false);if(!busy)Poll();
 }
 void MuteBoth(){if(consent.Enabled){MicsOff();return;}settings.Mic[0]=settings.Mic[1]=false;UpdateShared(false);}
 void StopShared(){
  if(session==null||shared.Stopping)return;
  settings.Disarm();shared.Stopping=true;shared.Active=shared.Starting=false;
  shared.Notice="Restoring your audio settings…";
  if(autoSession)session.StopForHandoff();else session.Stop();
  UpdateShared(false);RefreshHome();
 }
 void ObserveSession(){
  if(session==null||closing)return;
  int continuing=session.ContinuingMics;
  stability.AudioState(session.Running,session.Holding,session.GuestGaps,session.LongestGap,session.FirstIssue!=""||session.SecondIssue!="",continuing);
  stability.Worker(session);
  if(shared.DuckFailed!=session.DuckFailed){
   shared.DuckFailed=session.DuckFailed;
   if(sharingPage)Invalidate(true);
  }
  if(!shared.Stopping&&(shared.Holding!=session.Holding||shared.Continuing!=continuing)){
   shared.Holding=session.Holding;shared.Continuing=continuing;if(sharingPage)Invalidate(true);
   SharingStatus();
  }
  if(session.Done){
   bool wasAuto=autoSession,expected=shared.Stopping;
   sharedTimer.Stop();session.Join();string error=session.Error;session=null;autoSession=false;
   settings.Disarm();shared.Stopping=shared.Active=shared.Starting=false;
   Array.Clear(shared.Meter,0,shared.Meter.Length);
   shared.Mirroring=shared.DuckFailed=false;
   stability.End();stability.Note(expected?"Sharing stopped":"Audio worker ended unexpectedly");
   if(wasAuto&&!expected&&rule.Enabled)AutoFailure(error==""?"The headset connection changed.":error);
   UpdateTray();RefreshHome();
   generation++;
   // Use a recent confirmed scan as soon as the worker closes its streams.
   // A slow shutdown or a manual stop must get a fresh scan instead.
   if(wasAuto&&expected&&rule.Enabled&&handoffAt>=0&&runTime.ElapsedMilliseconds-handoffAt<700){
    try{router.Handoff(C,id=>{Audio.Set(id);stability.Route(C,settings,id);});}catch(Exception e){stability.Problem("Playback handoff",e);router.Invalidate();}
   }else router.Invalidate();
   handoffAt=-1;
   UpdateShared(false);
   if(!busy)Poll();
   if(!wasAuto&&error!=""){
    Restore();MessageBox.Show(this,error,"Shared mode stopped",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   }
   return;
  }
  if(shared.Stopping)return;
  if(shared.Issues[0]!=session.FirstIssue||shared.Issues[1]!=session.SecondIssue||shared.Mirroring!=session.Mirroring||shared.Active!=session.Running||shared.Notice!=session.Notice||shared.SpeakerReady!=session.HasSpeakers){
   shared.Active=session.Running;shared.Starting=!shared.Active;shared.Mirroring=session.Mirroring;
   shared.SpeakerReady=session.HasSpeakers;shared.Notice=session.Notice;
   if(shared.Active&&autoSession&&autoIssue!=""){autoIssue="";rule.Reset();}
   UpdateShared(false);RefreshHome();SharingStatus();
  }
  if(Visible&&sharingPage)for(int i=0;i<4;i++){
   float next=i==0?session.Meter1:i==1?session.Meter2:i==2?session.SourceMeter:session.GuestMeter;
   if(next==shared.Meter[i])continue;
   shared.Meter[i]=next;sharedTiles[i<2?"mic"+i:"guest"].Invalidate();
  }
 }
 void CloseShared(){
  sharedTimer.Stop();sharedTimer.Dispose();
  if(session==null)return;
  session.Join();
  if(!autoSession&&session.Error!="")MessageBox.Show(session.Error,"SoundFlip audio settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);
 }
}
