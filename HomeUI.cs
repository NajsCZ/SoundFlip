// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

sealed partial class SoundFlip {
 long handoffAt=-1;
 readonly Dictionary<string,Tile> homeTiles=new Dictionary<string,Tile>();
 readonly Stopwatch runTime=Stopwatch.StartNew();
 AutoShare rule=new AutoShare();
 MicConsent consent=new MicConsent();
 bool autoSession,changingSettings;
 string autoIssue="";

 void SetupHome(){
  foreach(var area in Design.HomeAreas){
   var tile=new Tile(area.Key,area.Value,ui.HomeButton);
   tile.Click+=delegate{HomeClick(tile);};
   homeTiles.Add(area.Key,tile);Controls.Add(tile);
  }
  ShowPage(true,false);
 }
 void ShowPage(bool home,bool mixer){
  sharingPage=mixer;ui.home=home;
  foreach(var kv in controls)kv.Value.Visible=!mixer&&(!home||Design.Footer(kv.Key));
  foreach(var kv in homeTiles)kv.Value.Visible=!mixer&&(home||kv.Key=="page");
  foreach(var kv in sharedTiles)kv.Value.Visible=mixer&&shared.ShowTile(kv.Key);
  RefreshHome();Invalidate(true);
 }
 void RefreshHome(){
  ui.autoMics=consent.Enabled;
  ui.together=rule.Enabled;ui.sharing=session!=null&&!shared.Stopping&&(!autoSession||shared.Active);
  var open=controls["share"];
  string caption=ui.Caption("share");
  if(open.AccessibleName!=caption)open.AccessibleName=caption;
  string hint=rule.Enabled?(autoIssue!=""?autoIssue:"View both headsets and adjust guest volume."):
    "Set up manual sharing, microphones and local talk.";
  if(tip.GetToolTip(open)!=hint)tip.SetToolTip(open,hint);
  for(int i=0;i<2;i++){
   var h=settings.GetHead(C,i);
   ui.headNames[i]=h==null?"":h.FriendlyName;
   ui.power[i]=h==null?"":router.State(h);
  }
  foreach(var p in homeTiles){
   string k=p.Key,label=ui.HomeLabel(k);
   var tile=p.Value;
   if(tile.AccessibleName!=label)tile.AccessibleName=label;
   string help=label;
   if(k=="together")help=rule.Enabled?"Turn off automatic sharing. Normal switching will stay on.":
     "Automatically copy the main headset to the guest only when both are on. Microphones stay off.";
   if(k=="autoMics")help=consent.Enabled?"Turn off both local mics. Keep sharing audio.":"Remember this pair for two-way local talk whenever both headsets are on.";
   if(k=="switching")help="Switch between a single headset and speakers. Turning this off also turns off Auto share.";
   if(k=="calls")help=ui.includeCalls?
    (ui.callIssue&&C.Enabled?"Calls may use a different output. Check Windows playback defaults and set the app output to Default.":
    "Turn off to stop following future switches. The current Windows call output will stay selected."):
    "Also switch incoming calls. Set your voice app's output to Default. Microphones stay as configured.";
   if(k=="report")help="Review app events and save a diagnostic report.";
   if(k=="page")help=ui.home?"Add, remove or lock devices and change how they are detected.":"Return to the main screen.";
   if(k=="fallback"||k=="first"||k=="secondHead"){
    if(rule.Enabled)help+=". Turn off Auto share to change devices.";
    else if(session!=null)help+=". Stop sharing to change devices.";
   }
   if(tip.GetToolTip(tile)!=help)tip.SetToolTip(tile,help);
  }
  if(!sharingPage){
   foreach(var tile in homeTiles.Values)if(tile.Visible)tile.Invalidate();
   controls["share"].Invalidate();
  }
 }
 void LoadPreferences(){
  ui.includeCalls=CallPreference.Load(callPath);
  try{settings=SharedSettings.Load(sharedPath);}catch(Exception e){stability.Problem("Shared preferences load",e);settings=new SharedSettings();}
  rule=AutoShare.Load(autoPath);
  // A stale or edited opt-in must not transfer to a newly discovered headset.
  if(rule.Enabled&&(!C.Enabled||!rule.Matches(settings)||settings.Validate(C)!=null)){
   stability.Note("Auto share disabled after profile validation");rule.Disable();try{rule.Save(autoPath);}catch(Exception e){stability.Problem("Auto share save",e);problemSaving=true;}
  }
  consent=MicConsent.Load(micPath);
  if(consent.Enabled&&(!rule.Enabled||!consent.Matches(settings,C))){
   stability.Note("Auto mics disabled after profile validation");consent.Disable();try{consent.Save(micPath);}catch(Exception e){stability.Problem("Auto mics save",e);problemSaving=true;}
  }
 }
 void SetupPreferences(){
  settings.Populate(C,inputs);
  if(rule.Enabled)PrepareMirror();
  shared=new SharedDesign(settings){Automatic=rule.Enabled,AutoMics=consent.Enabled};
  foreach(var t in sharedTiles.Values)t.RenderWith(shared.PaintButton);
  ShowPage(true,false);
 }
 void PrepareMirror(){
  settings.Disarm();settings.Voice=null;
  settings.GuestName=SharedSettings.MirrorName;settings.GuestPid=SharedSettings.MirrorMain;
  settings.GuestStarted=0;
 }
 void AutoOff(){
  // Always stop the local stream even if the preferences file became read-only.
  rule.Disable();autoIssue="";shared.Automatic=false;
  if(autoSession)StopShared();
  if(consent.Enabled)ForgetMics();
  try{rule.Save(autoPath);}
  catch(Exception e){
   stability.Problem("Auto share preference",e);try{File.Delete(autoPath);}catch(Exception){
    MessageBox.Show(this,"Sharing stopped for now. Auto share could resume after a restart. "+e.Message,"SoundFlip");
   }
  }
  if(sharingPage)ShowPage(true,false);
  UpdateTray();RefreshHome();
 }
 void ForgetMics(){
  consent.Disable();shared.AutoMics=false;settings.Disarm();
  try{consent.Save(micPath);}
  catch(Exception e){
   stability.Problem("Auto mics preference",e);try{File.Delete(micPath);}catch(Exception){
    MessageBox.Show(this,"Microphones stopped. Your previous choice could return after a restart. "+e.Message,"SoundFlip");
   }
  }
 }
 void MicsOff(){
  // Stop before any file operations. A fresh worker has no mic capability.
  if(autoSession)StopShared();
  ForgetMics();rule.Reset();
  if(sharingPage)ShowPage(true,false);
  UpdateTray();Changed();
 }
 void ToggleTogether(){EnableSharing(false);}
 void EnableSharing(bool withMics){
  if(changingSettings)return;
  if(withMics&&consent.Enabled){MicsOff();return;}
  if(!withMics&&rule.Enabled){AutoOff();Changed();return;}
  if(session!=null&&!autoSession){MessageBox.Show(this,"Stop manual sharing first.","Auto share");return;}
  settings.Populate(C,inputs);
  if(!C.Pair||settings.GetHead(C,0)==null||settings.GetHead(C,1)==null){
   MessageBox.Show(this,"Choose both headsets and speakers on Home first.","Auto share");return;
  }
  string reason=settings.Validate(C);
  if(reason!=null){MessageBox.Show(this,reason,"Auto share");return;}
  changingSettings=true;
  try{
   var a=Design.Brief(settings.GetHead(C,0).FriendlyName);
   var b=Design.Brief(settings.GetHead(C,1).FriendlyName);
   var approval=new MicConsent();
   var choice=new SharedSettings{Phones=(string[])settings.Phones.Clone(),Mics=(string[])settings.Mics.Clone()};
   string ask;
   if(withMics){
    inputs=Audio.Scan(1);
    for(int i=0;i<2;i++)if(choice.Mics[i]=="")
     choice.Mics[i]=SharedSettings.MicFor(choice.GetHead(C,i),inputs);
    reason=approval.Validation(choice,C,inputs);
    if(reason!=null){
     MessageBox.Show(this,reason+"\n\nConnect both headsets. Turn off Auto share, open Shared mode and select the microphone under each headset. Return Home and try Auto mics again.","Auto mics");
     return;
    }
    bool g935=Config.Same(choice.GetHead(C,0).Sensor,Detector.G935)||Config.Same(choice.GetHead(C,1).Sensor,Detector.G935);
    ask="Talk to each other automatically?\n\n"+a+"\n"+inputs[choice.Mics[0]]+"\n\n"+b+"\n"+inputs[choice.Mics[1]]+
     "\n\nSoundFlip opens these two microphones for local talk whenever both headsets are on, including after a restart and while minimized."+
     (g935?" Already active microphones can stay on for up to 5 seconds during a G935 power check.":"")+
     "\n\nNo voice chat connection is added. Turn off Auto mics on Home or in the tray to stop.";
    if(!rule.Enabled)ask+="\n\nThis also enables Auto share, automatic switching and Start with Windows.";
   }else ask="Share sound automatically?\n\n"+a+"  →  "+b+"\n\n"+
     "Both on   ·   Play the same audio on both.\nOne on   ·   Play only on that headset.\nBoth off   ·   Use your speakers.\n\n"+
     "Microphones stay off. This also turns on automatic switching and Start with Windows. You can turn startup off separately.";
   if(MessageBox.Show(this,ask,withMics?"Turn on Auto mics":"Turn on Auto share",MessageBoxButtons.YesNo,
     MessageBoxIcon.Question,withMics?MessageBoxDefaultButton.Button2:MessageBoxDefaultButton.Button1)!=DialogResult.Yes||closing)return;
   if(!rule.Enabled&&!ui.startup){
    SetStartup(true);
    if(closing)return;
    if(!ui.startup)MessageBox.Show(this,"This copy will share when you open it. To launch it at sign-in, select Start with Windows on Home.","Auto share");
   }
   if(withMics){
    if(!approval.Enable(choice)||!approval.Matches(choice,C))throw new InvalidOperationException("The selected microphones changed. Try again.");
    settings.Mics=choice.Mics;
   }
   // Save dependencies before either opt-in. Never infer microphone consent
   // from existing playback preferences or restore a previous voice bridge.
   settings.Save(sharedPath);
   bool previous=C.Enabled;
   C.Enabled=true;
   var next=new AutoShare();next.Enable(settings.Phones[0],settings.Phones[1]);
   try{
    if(!next.Enabled)throw new InvalidOperationException("Select two different headsets.");
    C.Save(configPath);next.Save(autoPath);
   }catch{
    C.Enabled=previous;Save();throw;
   }
   rule=next;PrepareMirror();shared.Automatic=true;autoIssue="";
   if(withMics){
    try{approval.Save(micPath);}
    catch{UpdateTray();Changed();throw;}
    if(autoSession)StopShared();
    consent=approval;shared.AutoMics=true;
   }
   changingSettings=false;
   UpdateTray();Changed();
  }finally{changingSettings=false;}
 }
 void ToggleCalls(){
  if(changingSettings||closing)return;
  if(session!=null){
   MessageBox.Show(this,autoSession?"Turn off one headset and wait for Auto share to stop, then try again. Your Auto mics choice will be kept.":
    "Stop manual sharing first. Include calls applies to automatic switching.","Include calls");
   return;
  }
  bool enable=!ui.includeCalls;
  if(enable&&(!C.Enabled||!C.Pair)){
   MessageBox.Show(this,"Choose your headset and speakers, then turn on Auto switch first.","Include calls");
   return;
  }
  changingSettings=true;
  try{
   if(enable){
    string ask="Switch incoming calls with your music?"+
     "\n\nWhen all headsets are off, people nearby may hear your call on your speakers or monitor. With Auto share, your guest may hear it too."+
     "\n\nIn Discord, set Voice & Video → Output Device to Default. In the Windows volume mixer, use Default for Discord."+
     "\n\nThis changes the Windows communications output only. Your microphone stays as configured. Turning this off leaves the current output selected.";
    if(MessageBox.Show(this,ask,"Include calls",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
      MessageBoxDefaultButton.Button2)!=DialogResult.Yes||closing)return;
   }
   try{CallPreference.Save(callPath,enable);}
   catch(Exception e){
    stability.Problem("Include calls preference",e);
    if(!enable){ui.includeCalls=false;ui.callIssue=false;RefreshHome();}
    MessageBox.Show(this,enable?"Could not save your choice. Include calls is off.":
     "Include calls is off for now. It could turn on again after a restart. Check write access to Local AppData.","SoundFlip");
    return;
   }
   ui.includeCalls=enable;ui.callIssue=false;
   stability.Note(enable?"Include calls enabled":"Include calls disabled");
   RefreshHome();
  }finally{changingSettings=false;}
  // Enabling should also work when music already plays on the monitor.
  // Disabling does not write any Windows defaults.
  if(enable){generation++;router.Invalidate();if(!busy)Poll();}
 }
 void ToggleSwitching(){
  if(!C.Pair){MessageBox.Show(this,"Choose a headset and speakers first.","SoundFlip");return;}
  if(session!=null&&!autoSession){MessageBox.Show(this,"Stop manual sharing first.","SoundFlip");return;}
  if(rule.Enabled)AutoOff();
  C.Enabled=!C.Enabled;Changed();
 }
 bool DevicesEditable(){
  if(rule.Enabled||session!=null){
   MessageBox.Show(this,rule.Enabled?"Turn off Auto share on Home before changing devices.":"Stop sharing before changing devices.","SoundFlip");
   return false;
  }
  return true;
 }
 void HomeClick(Tile tile){
  if(!closing&&tile.Key=="report"){ReportDialog.Show(stability);return;}
  if(!ready||closing||changingSettings||ui.scanning)return;
  try{
   string k=tile.Key;
   if(k=="page"){ShowPage(!ui.home,false);Redraw();homeTiles["page"].Focus();return;}
   if(k=="together"){ToggleTogether();return;}
   if(k=="autoMics"){EnableSharing(true);return;}
   if(k=="switching"){ToggleSwitching();return;}
   if(k=="calls"){ToggleCalls();return;}
   if(!DevicesEditable())return;
   if(k=="fallback"){OutputMenu(false,false,tile);return;}
   int i=k=="first"?0:1;
   var h=settings.GetHead(C,i);
   if(h==null){
    if(i==1&&settings.GetHead(C,0)==null){
     tip.Show("Choose the main headset first.",tile,0,45,2300);return;
    }
    OutputMenu(true,i==1,tile);return;
   }
   var menu=MenuFor();
   foreach(var candidate in C.Heads){
    var head=candidate;
    if(head.Id==""||SharedSettings.Virtual(head.Name))continue;
    bool swap=Config.Same(head.Id,settings.Phones[1-i]);
    Entry(menu,head.FriendlyName+(swap?"  ·  Swap":""),head==h,delegate{
     if(rule.Enabled||session!=null||head==h)return;
     if(swap){
      Array.Reverse(settings.Phones);Array.Reverse(settings.Mics);Array.Reverse(settings.Gain);
     }else settings.Select(i,head,inputs);
     settings.Disarm();SaveShared();RefreshHome();
    });
   }
   menu.Items.Add(new ToolStripSeparator());
   Entry(menu,"Add headset…",false,delegate{HandleHomeAdd(tile);});
   Entry(menu,"Manage devices…",false,delegate{C.Selected=C.Heads.IndexOf(h);ui.headState=router.State(h);ShowPage(false,false);Redraw();});
   menu.Show(tile,new Point(0,tile.Height));
  }catch(Exception e){stability.Problem("Home action",e);MessageBox.Show(this,e.Message,"SoundFlip");}
 }
 void HandleHomeAdd(Tile tile){
  try{if(DevicesEditable())OutputMenu(true,true,tile);}
  catch(Exception e){MessageBox.Show(this,e.Message,"SoundFlip");}
 }

 void UpdateTray(){
  muteItem.Visible=consent.Enabled||(session!=null&&!autoSession);
  muteItem.Text=consent.Enabled?"Turn off Auto mics":"Mute both mics";
  stopItem.Visible=session!=null||rule.Enabled;
  stopItem.Text=rule.Enabled?"Turn off Auto share":"Stop sharing";
  tray.Text=consent.Enabled?(session!=null&&!shared.Stopping?"SoundFlip • Auto mics • Right-click to turn off":"SoundFlip • Auto mics • Waiting for both headsets"):
   session!=null?(autoSession?"SoundFlip • Sharing on two headsets":"SoundFlip • Shared mode • Right-click for mute"):
   rule.Enabled?"SoundFlip • Auto share • Waiting for both headsets":"SoundFlip - Click to open, right-click for Exit";
 }
 void StopFromTray(){
  if(rule.Enabled){AutoOff();Changed();}else StopShared();
 }
 void StartWorker(bool automated){
  shared.Stopping=false;shared.Active=false;shared.Starting=true;
  autoSession=automated;handoffAt=-1;
  var pair=new SharedDevices(settings,C.Speakers.Id);
  session=new SharedSession(pair,automated,automated&&consent.Matches(settings,C),automated&&ui.includeCalls);
  shared.Notice=session.Notice;
  if(automated)session.Update(new SharedLevels(settings,shared.Power[0],shared.Power[1]),true);
  try{session.Start();}
  catch{session=null;autoSession=false;shared.Starting=false;throw;}
  stability.Begin(automated);
  sharedTimer.Start();UpdateTray();RefreshHome();UpdateShared(false);
 }
 void ScanAutomatic(){
  if(!rule.Enabled||closing||changingSettings||(session!=null&&!autoSession))return;
  if(!C.Enabled||!rule.Matches(settings)||settings.GetHead(C,0)==null||settings.GetHead(C,1)==null){
   AutoOff();return;
  }
  bool holding=session!=null&&session.Holding&&router.CanExtend(settings.GetHead(C,0),settings.GetHead(C,1),false);
  var action=rule.Poll(shared.Power[0],shared.Power[1],session!=null,shared.Stopping,runTime.ElapsedMilliseconds,holding);
  if(action==AutoAction.Stop){handoffAt=runTime.ElapsedMilliseconds;StopShared();return;}
  if(action!=AutoAction.Start)return;
  try{
   PrepareMirror();
   if(consent.Matches(settings,C))consent.Apply(settings,shared.Power[0],shared.Power[1],inputs);
   StartWorker(true);
  }catch(Exception e){stability.Problem("Auto share start",e);AutoFailure(e.Message);}
 }
 void AutoFailure(string message){
  stability.Note("Auto share retry scheduled");rule.Failed(runTime.ElapsedMilliseconds);autoIssue=message;
  tip.SetToolTip(controls["share"],message);
  UpdateTray();RefreshHome();
 }
 bool SharingStatus(){
  if(session!=null){
   if(shared.Stopping){Status("Switching audio","Returning to normal playback…");return true;}
   if(shared.Starting){Status("Starting shared audio",shared.Notice);return true;}
   if(autoSession){
    if(shared.Power[0]=="On"&&shared.Power[1]=="On")
     Status("Playing on both headsets",consent.Enabled?shared.MicInfo():"Auto share is on. Both microphones are off.");
    else Status("Checking headset power",session.Holding?shared.HoldInfo():"Sharing is paused until both headsets are on.");
   }else Status("Shared mode",shared.MicInfo());
   return true;
  }
  if(rule.Enabled&&autoIssue!=""&&shared.Power[0]=="On"&&shared.Power[1]=="On"){
   Status("Retrying Auto share",autoIssue);return true;
  }
  return false;
 }
}
