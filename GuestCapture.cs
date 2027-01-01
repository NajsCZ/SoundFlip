// SPDX-License-Identifier: MIT
using System;

// Only an explicit "All PC sound" selection may fall back to the main
// endpoint. A specific app must never turn into a capture of other apps.
internal static class GuestCapture {
 static IAudioPipe Require(IAudioPipe stream){
  if(stream==null)throw new InvalidOperationException("Windows did not provide an audio stream.");
  return stream;
 }
 public static IAudioPipe Open(int pid,string main,string guest,int self,
                               Func<int,bool,IAudioPipe> process,Func<string,IAudioPipe> mirror,
                               out bool mirrored,out string note){
  mirrored=false;note="";
  if(pid==SharedSettings.PartnerOnly)return null;
  if(pid<SharedSettings.MirrorMain)throw new InvalidOperationException("Select a guest audio source.");
  if(String.IsNullOrEmpty(main)||String.IsNullOrEmpty(guest)||Config.Same(main,guest))
   throw new InvalidOperationException("Choose two different headsets.");
  if(pid>0){
   if(pid==self)throw new InvalidOperationException("Choose an app other than SoundFlip.");
   try{return Require(process(pid,false));}
   catch(OperationCanceledException){throw;}
   catch(Exception ex){
    throw new InvalidOperationException("Could not share the selected app. Other apps were not shared.\n"+ex.Message,ex);
   }
  }
  if(pid==0){
   try{return Require(process(self,true));}
   catch(OperationCanceledException){throw;}
   catch(Exception ex){
    // No application stream was obtained. Fall back only to a narrower
    // audio source with return filtering in the mixer.
    note=ex.Message;
   }
  }
  try{
   var stream=Require(mirror(main));
   mirrored=true;
   return stream;
  }catch(OperationCanceledException){throw;}
  catch(Exception ex){
   throw new InvalidOperationException("Could not mirror the main headset. Check its Windows playback settings and close any app using exclusive mode.\n"+
    ex.Message+(note==""?"":"\n\nAll PC sound also failed.\n"+note),ex);
  }
 }
}
