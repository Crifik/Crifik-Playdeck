using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Microsoft.Win32;

namespace CrifikPlaydeck {
static class Hardware {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Display{
  public int Size;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Device;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Name;
  public int Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Id;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Key;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplayDevices(string name,uint index,ref Display device,int flags);
 public static string CPU(){
  try{return ((string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","")).Replace("(R)","").Replace("(TM)","").Trim();}catch{return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")??"CPU";}
 }
 public static string GPU(){
  var d=new Display();d.Size=Marshal.SizeOf(typeof(Display));
  for(uint i=0;EnumDisplayDevices(null,i,ref d,0);i++)if((d.Flags&4)!=0)return d.Name;
  return "GPU";
 }
}
// Windows GPU Engine counters. Sum per physical 3D engine, report the busiest.
class GpuCounters:IDisposable {
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhOpenQuery(string source,IntPtr data,out IntPtr q);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr q,string path,IntPtr user,out IntPtr c);
 [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr q);
 [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr q);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhGetFormattedCounterArrayW(IntPtr c,uint fmt,ref uint size,out uint count,IntPtr buffer);
 IntPtr query,ctr;bool tried;
 public int Poll(){
  try{
   if(!tried){
    tried=true;
    if(PdhOpenQuery(null,IntPtr.Zero,out query)!=0||PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out ctr)!=0)return -1;
   }
   if(ctr==IntPtr.Zero||PdhCollectQueryData(query)!=0)return -1;
   uint bytes=0,count;
   PdhGetFormattedCounterArrayW(ctr,512,ref bytes,out count,IntPtr.Zero);
   if(bytes==0||bytes>8000000)return -1;
   var buf=Marshal.AllocHGlobal((int)bytes);
   try{
    if(PdhGetFormattedCounterArrayW(ctr,512,ref bytes,out count,buf)!=0)return -1;
    var sums=new Dictionary<string,double>();double max=-1;
    for(int i=0;i<count&&24*(i+1)<=bytes;i++){
     int pos=i*24;if(Marshal.ReadInt32(buf,pos+8)>1)continue;
     string key=Marshal.PtrToStringUni(Marshal.ReadIntPtr(buf,pos));
     if(key==null||!key.EndsWith("engtype_3D"))continue;
     int s=key.IndexOf("luid_",StringComparison.Ordinal);if(s<0)continue;
     key=key.Substring(s);double prev;sums.TryGetValue(key,out prev);
     var n=BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf,pos+16));
     if(n>=0&&n<=101)max=Math.Max(max,sums[key]=prev+n);
    }
    return Math.Min(100,(int)Math.Round(max));
   }finally{Marshal.FreeHGlobal(buf);}
  }catch{return -1;}
 }
 public void Dispose(){if(query!=IntPtr.Zero)PdhCloseQuery(query);}
}
}
