// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Reflection;

// Run against the exact release binary before packaging it. No audio devices,
// form instances, registry entries or profile settings are needed for this test.
static class CompatibilityTests {
 // Some newer runtimes expose string overloads absent from .NET Framework
 // 4.8. Source that uses optional arguments can bind to them on Mono.
 static void VerifyStringMethod(MethodInfo method){
  if(method==null||method.DeclaringType!=typeof(string))return;
  var a=method.GetParameters();
  switch(method.Name){
   case "Trim":
    if(a.Length==0)return;
    goto case "TrimEnd";
   case "TrimStart":case "TrimEnd":
    if(a.Length==1&&a[0].ParameterType==typeof(char[]))return;
    break;
   case "Contains":case "StartsWith":case "EndsWith":
    if(a.Length>0&&a[0].ParameterType==typeof(string)&&(method.Name!="Contains"||a.Length==1))return;
    break;
   case "Split":
    if(a.Length>0&&a[0].ParameterType.IsArray)return;
    break;
   case "Replace":
    if(a.Length==2)return;
    break;
   default:return;
  }
  throw new MissingMethodException("Unsupported .NET Framework string overload: "+method);
 }
 static void Verify(string path){
  var assembly=Assembly.Load(File.ReadAllBytes(path));
  var module=assembly.ManifestModule;
  int refs=0;
  // Resolve the contiguous TypeRef metadata table (ECMA-335, table 0x01).
  // Mono can resolve a type in its own mscorlib even when Windows cannot.
  for(int row=1;row<=0xFFFFFF;row++){
   Type type;
   try{type=module.ResolveType(0x01000000|row);}
   catch(ArgumentOutOfRangeException){break;}
   if(type==null)throw new TypeLoadException("Unresolved type reference "+row);
   if(type.FullName=="System.Collections.Generic.Queue`1"&&type.Assembly.GetName().Name=="mscorlib")
    throw new TypeLoadException("Queue<T> points to mscorlib. Check the Windows Framework references.");
   refs++;
  }
  if(refs==0)throw new Exception("No type references found");
  // Resolve MemberRef (ECMA-335 table 0x0A) in addition to TypeRef. A
  // working System.String TypeRef alone would miss the legacy TrimEnd failure.
  int members=0;
  for(int row=1;row<=0xFFFFFF;row++){
   MemberInfo member;
   try{member=module.ResolveMember(0x0A000000|row);}
   catch(ArgumentOutOfRangeException){break;}
   if(member==null)throw new MissingMemberException("Unresolved member reference "+row);
   VerifyStringMethod(member as MethodInfo);
   members++;
  }
  if(members==0)throw new Exception("No member references found");
  var window=assembly.GetType("SoundFlip",true);
  foreach(var field in window.GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public))
   if(field.FieldType==null)throw new Exception("Unknown window field "+field.Name);
  var history=assembly.GetType("Stability",true);
  var log=Activator.CreateInstance(history,true);
  var note=history.GetMethod("Note");
  for(int i=0;i<620;i++)note.Invoke(log,new object[]{"test ["+i+"]"});
  var report=(string)history.GetMethod("Report").Invoke(log,null);
  if(report.Contains("test [19]")||!report.Contains("test [20]")||!report.Contains("test [619]"))
   throw new Exception("Diagnostic history failed in release binary");
  var dialog=assembly.GetType("ReportDialog",true);
  var lastLine=dialog.GetMethod("LastLineStart",BindingFlags.Static|BindingFlags.NonPublic);
  int caret=(int)lastLine.Invoke(null,new object[]{report});
  if(caret<=0||caret>=report.Length||report[caret-1]!='\n'||!report.Substring(caret).Contains("test [619]"))
   throw new Exception("Preview did not reach the latest event");
  Console.WriteLine("Passed {0} type references, {1} member references, window field resolution and report preview in {2}.",refs,members,assembly.GetName().Version);
 }
 static int Main(string[] args){
  try{Verify(args.Length==0?"SoundFlip.exe":args[0]);return 0;}
  catch(Exception e){Console.Error.WriteLine(e.GetBaseException().Message);return 1;}
 }
}
