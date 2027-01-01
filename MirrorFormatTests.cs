// SPDX-License-Identifier: MIT
using System;
using System.Runtime.InteropServices;

// Synthetic WAVEFORMAT packets exercise the same copy, decoding and rate
// conversion as the real endpoint. No audio devices or recordings are used.
internal static class MirrorFormatTests {
 static int passed;
 static void Check(bool ok,string name){
  if(!ok)throw new Exception("Headset mirror: "+name);
  passed++;
 }
 static bool Near(float x,float y){return Math.Abs(x-y)<0.00001f;}
 static MirrorFormat Format(int rate,int channels,int bits,int tag,int mask=-1,int valid=0){
  IntPtr wave=Marshal.AllocCoTaskMem(40);
  try{
   int block=bits*channels/8;
   Marshal.WriteInt16(wave,0,(short)(mask<0?tag:-2));
   Marshal.WriteInt16(wave,2,(short)channels);
   Marshal.WriteInt32(wave,4,rate);
   Marshal.WriteInt32(wave,8,rate*block);
   Marshal.WriteInt16(wave,12,(short)block);
   Marshal.WriteInt16(wave,14,(short)bits);
   Marshal.WriteInt16(wave,16,(short)(mask<0?0:22));
   Marshal.WriteInt16(wave,18,(short)(valid==0?bits:valid));
   Marshal.WriteInt32(wave,20,mask);
   var subtype=new Guid(tag,0,16,128,0,0,170,0,56,155,113);
   Marshal.StructureToPtr(subtype,IntPtr.Add(wave,24),false);
   return new MirrorFormat(wave);
  }finally{Marshal.FreeCoTaskMem(wave);}
 }
 static void Invalid(int channels,int bits,int tag,int mask,int valid){
  try{Format(48000,channels,bits,tag,mask,valid);}
  catch(InvalidOperationException){passed++;return;}
  throw new Exception("Invalid endpoint format accepted.");
 }
 static float[] Read(MirrorFormat format,Array samples,int frames){
  float[] result=new float[2*format.Prepare(frames)];
  GCHandle data=GCHandle.Alloc(samples,GCHandleType.Pinned);
  try{
   format.CopyPacket(data.AddrOfPinnedObject(),(uint)frames,false);
   Check(format.ConvertPacket(result,frames,false)*2==result.Length,"packet length");
   return result;
  }finally{data.Free();}
 }
 static void Decode(){
  var f=Read(Format(48000,2,32,3,3),new float[]{0.75f,-0.5f,float.NaN,float.PositiveInfinity},2);
  Check(f[0]==0.75f&&f[1]==-0.5f&&f[2]==0&&f[3]==0,"float stereo");
  f=Read(Format(48000,1,64,3),new double[]{-0.125},1);
  Check(f[0]==-0.125f&&f[1]==f[0],"double mono");
  f=Read(Format(48000,1,8,1),new byte[]{0,128,255},3);
  Check(f[0]==-1&&f[2]==0&&f[4]==127/128f,"unsigned PCM");
  f=Read(Format(48000,2,16,1),new short[]{-32768,16384},1);
  Check(f[0]==-1&&f[1]==0.5f,"signed PCM");
  f=Read(Format(48000,2,24,1,3),new byte[]{0,0,0xC0,0,0,0x20},1);
  Check(f[0]==-0.5f&&f[1]==0.25f,"packed 24-bit");
  f=Read(Format(48000,2,32,1,3,24),new int[]{0x400000FF,-1073741824},1);
  Check(f[0]==0.5f&&f[1]==-0.5f,"left-aligned valid bits");
  Invalid(2,32,2,3,32);Invalid(2,32,3,1,32);Invalid(2,16,1,3,24);
  Invalid(2,16,3,3,16);Invalid(2,24,1,0x40003,24);
 }
 static void Surround(){
  foreach(int mask in new[]{0x63F,0xFF,0}){
   var samples=new float[64];
   for(int i=0;i<8;i++)samples[i*8+i]=1;
   var f=Read(Format(48000,8,32,3,mask),samples,8);
   Check(f[0]>0&&f[1]==0&&f[2]==0&&f[3]==f[0],"front speakers");
   Check(f[4]>0&&f[4]==f[5]&&f[6]>0&&f[6]==f[7],"center and LFE");
   Check(f[8]>0&&f[9]==0&&f[10]==0&&f[11]==f[8],"rear speakers");
   Check(f[12]>0&&f[13]==0&&f[14]==0&&f[15]==f[12],"side speakers");
  }
  var side=Read(Format(48000,6,32,3,0x60F),new float[]{0,0,0,0,0,-0.5f},1);
  Check(side[0]==0&&side[1]<0,"5.1 side right");
 }
 static void Rate(int rate){
  int frames=rate/10;
  var samples=new float[frames];
  for(int i=0;i<frames;i++)samples[i]=(float)(0.5*Math.Sin(i*2*Math.PI*1000/rate));
  var reference=Read(Format(rate,1,32,3),samples,frames);
  Check(reference.Length==9600,"100 ms at "+rate);
  var format=Format(rate,1,32,3);
  var block=new float[format.Prepare(173)*2];
  int offset=0,crossings=0;float peak=0;bool same=true;
  GCHandle data=GCHandle.Alloc(samples,GCHandleType.Pinned);
  try{
   for(int i=0;i<frames;){
    int n=Math.Min(frames-i,1+(i*17)%173);
    format.CopyPacket(IntPtr.Add(data.AddrOfPinnedObject(),i*4),(uint)n,false);
    int got=format.ConvertPacket(block,n,false);
    for(int k=0;k<got;k++){
     float x=block[2*k];
     if(!Near(x,reference[offset])||x!=block[2*k+1])same=false;
     if(offset>=960){
      if(x>0&&reference[offset-2]<=0)crossings++;
      peak=Math.Max(peak,Math.Abs(x));
     }
     offset+=2;
    }
    i+=n;
   }
   Check(same&&offset==9600,"packet continuity at "+rate);
   Check(crossings>=89&&crossings<=91&&peak>0.49&&peak<0.51,"pitch and amplitude at "+rate);
   format.CopyPacket(IntPtr.Zero,137,true);
   int silent=format.ConvertPacket(block,137,true);
   bool quiet=true;for(int k=0;k<silent*2;k++)quiet&=block[k]==0;
   Check(quiet&&silent==(int)Math.Ceiling(137*48000.0/rate),"silent clock at "+rate);
   format.ResetHistory();
   format.CopyPacket(data.AddrOfPinnedObject(),173,false);
   int size=format.ConvertPacket(block,173,false);
   bool reset=true;for(int k=0;k<size*2;k++)reset&=Near(block[k],reference[k]);
   Check(reset&&size==block.Length/2,"discontinuity reset at "+rate);
  }finally{data.Free();format.Clear();}
 }
 internal static int Run(){
  passed=0;
  Decode();Surround();
  foreach(int rate in new[]{8000,44100,48000,88200,96000,192000})Rate(rate);
  var input=new float[9600];
  for(int i=0;i<input.Length;i++)input[i]=(float)Math.Sin(2*Math.PI*i*32000/96000);
  var filtered=Read(Format(96000,1,32,3),input,input.Length);
  float peak=0;
  for(int i=960;i<filtered.Length;i++)peak=Math.Max(peak,Math.Abs(filtered[i]));
  Check(peak<0.002f,"reject ultrasonic alias while downsampling");
  return passed;
 }
}
