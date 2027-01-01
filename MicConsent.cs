// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// A local conversation is a separate opt-in from sharing playback. Do not
// derive permission from a selected mic, a remembered gain or a model name.
sealed class MicConsent {
 const string Header="SoundFlip Local Microphones 1";
 sealed class Pair {
  public string[] Phones,Mics,Sensors={"",""},Models={"",""};
  public bool Bound;
  public bool Same(SharedSettings s){
   if(s==null||s.Phones==null||s.Mics==null||s.Phones.Length!=2||s.Mics.Length!=2)return false;
   for(int i=0;i<2;i++)
    if(!Config.Same(Phones[i],s.Phones[i])||!Config.Same(Mics[i],s.Mics[i]))return false;
   return true;
  }
 }
 Pair selected,reviewed;
 bool checkedInputs;
 public bool Enabled{get{return selected!=null;}}
 static bool Id(string s){
  if(String.IsNullOrWhiteSpace(s)||s.Length>1024||s!=s.Trim())return false;
  foreach(char ch in s)if(Char.IsControl(ch)||ch=='\uFFFD')return false;
  return true;
 }
 static Pair Snapshot(SharedSettings s){
  if(s==null||s.Phones==null||s.Mics==null||s.Phones.Length!=2||s.Mics.Length!=2)return null;
  var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in new[]{s.Phones,s.Mics})foreach(string id in row)if(!Id(id)||!ids.Add(id))return null;
  return new Pair{Phones=(string[])s.Phones.Clone(),Mics=(string[])s.Mics.Clone()};
 }
 static bool Physical(string label){
  return !String.IsNullOrWhiteSpace(label)&&!SharedSettings.Virtual(label)&&!Bridge.IsLine(label);
 }
 static bool Compatible(string a,string b){return a==""||b==""||Config.Same(a,b);}

 // Call before displaying the one-time confirmation. Bind the exact device
 // choices reviewed by the user. An offline input is never auto-replaced.
 public string Validation(SharedSettings s,Config c,IDictionary<string,string> activeInputs){
  checkedInputs=true;reviewed=null;
  var pair=Snapshot(s);
  if(pair==null)return "Choose two different headsets and their microphones first.";
  if(c==null||!c.Pair)return "Choose your two headsets and speakers on Home.";
  for(int i=0;i<2;i++){
   var h=s.GetHead(c,i);
   string name,slot=i==0?"main":"guest";
   if(h==null||!Physical(h.Name))return "Choose a physical "+slot+" headset.";
   if(activeInputs==null||!activeInputs.TryGetValue(pair.Mics[i],out name))
    return "Connect the "+slot+" microphone and select it again.";
   if(!Physical(name)||c.Taken(pair.Mics[i],null))return "Select the microphone on the "+slot+" headset.";
   string sensor=h.Sensor??"",output=SharedSettings.ModelId(h.Name),input=SharedSettings.ModelId(name);
   if((sensor!=""&&!Id(sensor))||!Compatible(sensor,output)||!Compatible(input,output)||!Compatible(input,sensor))
    return "Check the "+slot+" microphone and its headset receiver. They appear to be different models.";
   pair.Sensors[i]=sensor;pair.Models[i]=input;
  }
  pair.Bound=true;reviewed=pair;return null;
 }
 public bool Enable(SharedSettings s){
  var pair=checkedInputs?reviewed:Snapshot(s);
  Disable();
  if(pair==null||!pair.Same(s))return false;
  selected=pair;return true;
 }
 public void Disable(){selected=reviewed=null;checkedInputs=false;}
 public bool Matches(SharedSettings s){return Enabled&&selected.Same(s);}
 public bool Matches(SharedSettings s,Config c){
  if(!Matches(s)||c==null||!c.Pair)return false;
  for(int i=0;i<2;i++){
   var h=s.GetHead(c,i);
   if(h==null||!Physical(h.Name)||c.Taken(selected.Mics[i],null))return false;
   string model=SharedSettings.ModelId(h.Name),sensor=h.Sensor??"";
   if((selected.Bound&&!Config.Same(sensor,selected.Sensors[i]))||
      !Compatible(sensor,model)||!Compatible(model,selected.Models[i])||!Compatible(sensor,selected.Models[i]))return false;
  }
  return true;
 }
 bool Present(int i,IDictionary<string,string> inputs){
  string label;
  if(inputs==null||!inputs.TryGetValue(selected.Mics[i],out label)||!Physical(label))return false;
  string model=SharedSettings.ModelId(label);
  return (!selected.Bound||Config.Same(selected.Models[i],model))&&Compatible(selected.Sensors[i],model);
 }
 // Permission to keep already open local inputs, never to open new ones.
 // Require the exact reviewed pair, including the receiver assignments.
 public bool CanContinue(SharedSettings s,Config c,IDictionary<string,string> inputs){
  return Matches(s,c)&&selected.Bound&&s.Talk&&!s.SendVoice&&!s.UseWindowsMic&&s.Voice==null&&
   Present(0,inputs)&&Present(1,inputs);
 }
 // Only for the automatic local path. Call after every power/endpoint scan.
 // Null input inventory means no mic is ready. A single missing microphone
 // does not prevent the other person from being heard.
 public bool Apply(SharedSettings s,string power0,string power1,IDictionary<string,string> activeInputs){
  if(s==null)return false;
  s.Disarm();s.Voice=null;s.Auto[0]=s.Auto[1]=false;
  if(!Matches(s))return false;
  s.Talk=true;
  if(power0!="On"||power1!="On"||activeInputs==null)return false;
  for(int i=0;i<2;i++)s.Mic[i]=Present(i,activeInputs);
  return s.Mic[0]||s.Mic[1];
 }
 public void Save(string path){
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".new";
  var lines=new List<string>{Header,Enabled?"1":"0"};
  if(Enabled){
   lines.Add(selected.Bound?"1":"0");
   lines.AddRange(selected.Phones);lines.AddRange(selected.Mics);
   lines.AddRange(selected.Sensors);lines.AddRange(selected.Models);
  }
  try{
   File.WriteAllLines(tmp,lines,new UTF8Encoding(false,true));
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static MicConsent Load(string path){
  var result=new MicConsent();
  try{
   if(!File.Exists(path)||new FileInfo(path).Length>32768)return result;
   var lines=File.ReadAllLines(path,new UTF8Encoding(false,true));
   if(lines.Length!=11||lines[0]!=Header||lines[1]!="1"||(lines[2]!="1"&&lines[2]!="0"))return result;
   var pair=Snapshot(new SharedSettings{Phones=new[]{lines[3],lines[4]},Mics=new[]{lines[5],lines[6]}});
   if(pair==null)return result;
   pair.Bound=lines[2]=="1";
   for(int i=0;i<2;i++){
    string sensor=lines[7+i],model=lines[9+i];
    if(!pair.Bound&&(sensor!=""||model!=""))return result;
    if((sensor!=""&&!Id(sensor))||(model!=""&&!Id(model))||!Compatible(sensor,model))return result;
    pair.Sensors[i]=sensor;pair.Models[i]=model;
   }
   result.selected=pair;
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
   catch(NotSupportedException){}catch(System.Security.SecurityException){}
  return result;
 }
}
