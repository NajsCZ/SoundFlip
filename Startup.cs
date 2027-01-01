// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// The entry point is intentionally independent of the form's static state,
// embedded graphics, driver discovery and user settings.
static class Startup {
 const string MutexName=@"Local\G522Switch";
 const string ShowName=@"Local\SoundFlip.Restore.3000";
 const string AckName=@"Local\SoundFlip.Shown.3000";
 static string stage="Starting",log;
 static readonly object sync=new object();
 static int failed;
 internal static bool Quiet(string[] args){
  return Array.Exists(args,a=>string.Equals(a,"/tray",StringComparison.OrdinalIgnoreCase));
 }
 internal static string Summary(Exception problem){
  var e=problem.GetBaseException();
  return e.GetType().Name+" (0x"+e.HResult.ToString("X8")+")";
 }
 // Deliberately omit exception messages, paths, account/device names and
 // command line arguments from the file a user might share for support.
 static void Write(string line){
  ReportHistory.Record("App / "+line);
  try{
   lock(sync){
    if(log!=null)File.AppendAllText(log,DateTime.Now.ToString("HH:mm:ss.fff")+"  "+line+Environment.NewLine);
   }
  }catch(Exception){}
 }
 internal static bool OpenLog(string directory,string name){
  try{
   if(string.IsNullOrWhiteSpace(directory)||!Path.IsPathRooted(directory))return false;
   Directory.CreateDirectory(directory);
   string path=Path.Combine(directory,name);
   File.WriteAllText(path,"SoundFlip 3.0.1   "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+Environment.NewLine);
   log=path;return true;
  }catch(Exception){return false;}
 }
 static void BeginLog(){
  try{
   string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   if(local!=""&&OpenLog(Path.Combine(local,"G522Switch"),"Startup-3010.log"))return;
  }catch(Exception){}
  try{OpenLog(Path.GetTempPath(),"SoundFlip-Startup-3010.log");}catch(Exception){}
 }
 internal static void Mark(string value){
  if(failed!=0)return;
  stage=value;Write(value);
 }
 internal static void Warning(string value,Exception e){Write(value+" - "+Summary(e));}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int MessageBoxW(IntPtr parent,string text,string title,uint flags);
 static void Alert(string message){
  try{MessageBoxW(IntPtr.Zero,message,"SoundFlip 3.0.1",0x00050030);}
  catch(Exception){try{MessageBox.Show(message,"SoundFlip");}catch(Exception){}}
 }
 internal static void Fail(Exception e){
  if(Interlocked.Exchange(ref failed,1)!=0)return;
  string detail=stage+" - "+Summary(e);
  Write("ERROR  "+detail);ReportHistory.Flush();
  Alert("SoundFlip stopped during this step.\n\n"+detail+"\n"+e.GetBaseException().Message+
   "\n\nFor a short startup report, open Check-startup.cmd in the extracted folder.");
 }
 internal static void MissingHelper(bool exists){
  Interlocked.Exchange(ref failed,1);
  string issue=exists?"HeadsetControl.exe could not be verified.":"HeadsetControl.exe is missing.";
  Write(issue);ReportHistory.Flush();Alert(issue+"\n\nExtract the complete Windows ZIP to a new folder. Keep the original SoundFlip.exe and HeadsetControl.exe together.");
 }
 static bool Reopen(){
  try{
   using(var request=EventWaitHandle.OpenExisting(ShowName))
   using(var ack=EventWaitHandle.OpenExisting(AckName)){
    ack.Reset();request.Set();return ack.WaitOne(2300);
   }
  }catch(Exception){return false;}
 }
 [MethodImpl(MethodImplOptions.NoInlining)]
 static void RunWindow(bool quiet){
  Mark("Preparing Windows Forms");
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
  Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){
   Fail(e.Exception);Application.Exit();
  };
  Mark("Creating main window");
  using(var window=new SoundFlip(quiet))
  using(var timer=new System.Windows.Forms.Timer{Interval=300}){
   EventWaitHandle request=null,ack=null;
   try{
    try{
     request=new EventWaitHandle(false,EventResetMode.AutoReset,ShowName);
     ack=new EventWaitHandle(false,EventResetMode.AutoReset,AckName);
     timer.Tick+=delegate{
      if(request.WaitOne(0)&&!window.IsDisposed){
       window.Reopen();ack.Set();
      }
     };
     timer.Start();
    }catch(Exception e){Warning("Window activation unavailable",e);}
    Mark("Opening main window");
    Application.Run(window);
   }finally{
    timer.Stop();if(ack!=null)ack.Dispose();if(request!=null)request.Dispose();
   }
  }
 }
 [STAThread] static int Main(string[] args){
  try{
   bool first;
   bool quiet=Quiet(args);
   using(var instance=new Mutex(true,MutexName,out first)){
    if(!first){
     if(!quiet&&!Reopen())
      Alert("Another copy of SoundFlip or G522 Switch is running.\n\nOpen the hidden icons near the Windows clock, right-click the old copy and choose Exit. Then start this copy again.");
     return 0;
    }
    try{
     try{
      string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
      if(!String.IsNullOrEmpty(local))ReportHistory.Start(Path.Combine(local,"G522Switch"));
     }catch(Exception){}
     ReportHistory.Record("SoundFlip 3.0.1 / Session started");
     BeginLog();Mark(quiet?"Startup with Windows":"Manual launch");
     AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){
      var problem=e.ExceptionObject as Exception;if(problem!=null)Fail(problem);
     };
     RunWindow(quiet);
     if(failed==0)Mark("Closed");
     return failed==0?0:1;
    }finally{ReportHistory.Flush();instance.ReleaseMutex();}
   }
  }catch(Exception e){Fail(e);return 1;}
 }
}

// COM objects stay on the worker that enumerated them. Return strings only.
sealed class StartupDevices {
 public string ConsoleOutput,MediaOutput,CallOutput;
 public Exception InputFailure;
 public System.Collections.Generic.IDictionary<string,string> Outputs=new System.Collections.Generic.Dictionary<string,string>();
 public System.Collections.Generic.IDictionary<string,string> Inputs=new System.Collections.Generic.Dictionary<string,string>();
 public static StartupDevices Poll(bool needInputs){
  var result=new StartupDevices{Outputs=Audio.Scan()};
  // Sample both playback defaults for the diagnostic report.
  // A default can be temporarily unavailable while a driver restarts.
  try{result.ConsoleOutput=Audio.Default(0);}catch(Exception){}
  try{result.MediaOutput=Audio.Default(1);}catch(Exception){}
  try{result.CallOutput=Audio.Default(2);}catch(Exception){}
  // Losing microphone access must not dismantle a working playback route.
  if(needInputs)try{result.Inputs=Audio.Scan(1);}catch(Exception e){result.InputFailure=e;}
  return result;
 }
 public static System.Collections.Generic.IDictionary<string,string> ReadInputs(){
  try{return Audio.Scan(1);}catch(Exception e){Startup.Warning("No initial input list",e);}
  return new System.Collections.Generic.Dictionary<string,string>();
 }
}
