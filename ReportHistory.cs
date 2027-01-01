// SPDX-License-Identifier: MIT
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

// The caller supplies fixed event descriptions, enum labels and numeric values.
// Never pass exception messages, device names, paths, command arguments or audio.
static class ReportHistory {
 const string Stamp="yyyy-MM-dd'T'HH:mm:ss.fffzzz";
 const int StampLength=29,Capacity=600,MaxMessage=240,MaxBytes=512*1024;
 static readonly string[] lines=new string[Capacity];
 static readonly object memory=new object(),disk=new object();
 static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
 static int count,next;
 static string path;
 static Timer timer;
 static bool dirty,scheduled;
 static volatile bool persistent;
 public static bool Persistent {get{return persistent;}}

 static void Push(string row){
  lines[next]=row;next=(next+1)%Capacity;
  if(count<Capacity)count++;
 }
 static void Reset(){
  Array.Clear(lines,0,Capacity);count=next=0;
  scheduled=dirty=false;
 }
 static bool SingleLine(string s){
  foreach(char c in s)if(Char.IsControl(c)||Char.IsSurrogate(c)||c=='\u2028'||c=='\u2029')return false;
  return true;
 }
 static bool SavedRow(string row){
  DateTimeOffset parsed;
  return row.Length>StampLength+2&&row.Length<=StampLength+2+MaxMessage&&
   row[StampLength]==' '&&row[StampLength+1]==' '&&SingleLine(row)&&
   DateTimeOffset.TryParseExact(row.Substring(0,StampLength),Stamp,CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed);
 }
 // Initialize once for the instance that owns the tray. No files are touched
 // if this component is used in a test without an explicit absolute folder.
 public static void Start(string folder){
  lock(disk)lock(memory){
   Reset();path=null;persistent=false;
   try{
    if(String.IsNullOrWhiteSpace(folder)||!Path.IsPathRooted(folder))return;
    Directory.CreateDirectory(folder);
    path=Path.Combine(folder,"SoundFlip-history.log");
    File.Delete(path+".new");
    using(var file=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){
     if(file.Length<=MaxBytes){
      using(var reader=new StreamReader(file,utf8,false)){
       try{
        string row;
        while((row=reader.ReadLine())!=null)if(SavedRow(row))Push(row);
       }catch(DecoderFallbackException){Reset();}
      }
     }else file.SetLength(0);
    }
    if(timer==null)timer=new Timer(delegate{Flush();},null,Timeout.Infinite,Timeout.Infinite);
    persistent=true;
   }catch(Exception){persistent=false;}
  }
 }
 public static void Record(string line){
  if(String.IsNullOrWhiteSpace(line))return;
  try{
   if(line.Length>MaxMessage)line=line.Substring(0,MaxMessage);
   if(!SingleLine(line))return;
   lock(memory){
    Push(DateTimeOffset.Now.ToString(Stamp,CultureInfo.InvariantCulture)+"  "+line);
    dirty=true;
    if(path!=null&&timer!=null&&!scheduled){
     timer.Change(1500,Timeout.Infinite);scheduled=true;
    }
   }
  }catch(Exception){persistent=false;}
 }
 public static string Read(){
  lock(memory){
   var text=new StringBuilder();
   int oldest=(next+Capacity-count)%Capacity;
   for(int i=0;i<count;i++)text.Append(lines[(oldest+i)%Capacity]).Append("\r\n");
   return text.ToString();
  }
 }
 // Serialize disk work separately so Record never waits for a disk write.
 // A complete snapshot is under 512 KiB, even with three-byte UTF-8 characters.
 public static void Flush(){
  lock(disk){
   string snapshot;
   lock(memory){
    scheduled=false;
    if(!dirty||path==null)return;
    snapshot=Read();dirty=false;
   }
   try{
    File.WriteAllText(path+".new",snapshot,utf8);
    if(File.Exists(path))File.Replace(path+".new",path,null);
    else File.Move(path+".new",path);
    persistent=true;
   }catch(Exception){
    persistent=false;
    lock(memory)dirty=true;
    try{File.Delete(path+".new");}catch(Exception){}
   }
  }
 }
 // A pending timer always reads current memory, so a clear cannot resurrect
 // an old snapshot. Exported TXT files remain under the user's control.
 public static bool Clear(){
  lock(disk){
   lock(memory)Reset();
   if(path==null)return true;
   bool ok=true;
   try{File.Delete(path);}catch(Exception){ok=false;}
   try{File.Delete(path+".new");}catch(Exception){ok=false;}
   persistent=ok&&timer!=null;
   return ok;
  }
 }
}
