using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Management;

namespace CrifikPlaydeck {
class Meter {
 public string Device;
 public int CPU=-1,GPU=-1,RAM=-1,Hot=-1,Chip=-1;
 public double Used,Total;
}
class Sensors : IDisposable {
 [StructLayout(LayoutKind.Sequential)]struct Memory{public uint Size,Load;public ulong Total,Avail,Page,FreePage,Virtual,FreeVirtual,Extra;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memory m);
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
 [DllImport("kernel32.dll")]static extern IntPtr GetProcAddress(IntPtr lib,string name);
 [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr lib);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Init();
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Device(uint i,out IntPtr d);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Temp(IntPtr d,uint i,out uint temp);
 [StructLayout(LayoutKind.Sequential)]struct Usage{public uint gpu,ram;}
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Util(IntPtr d,out Usage u);
 GpuCounters counters=new GpuCounters();
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int DevName(IntPtr d,StringBuilder text,uint len);
 string deviceName;
 IntPtr lib,card;Init close;Temp thermal;Util usage;
 T Api<T>(string name)where T:class{return Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,name),typeof(T)) as T;}
 ulong before,idle;
 int wmiTemp=-1,wmiGpu=-1,wmiLoad=-1;
 DateTime retry;
 bool nvTried;
 void Nvidia(){
  nvTried=true;
  try{
   lib=LoadLibraryEx(Path.Combine(Environment.SystemDirectory,"nvml.dll"),IntPtr.Zero,0x800);
   if(lib==IntPtr.Zero||Api<Init>("nvmlInit_v2")()!=0)return;
   close=Api<Init>("nvmlShutdown");
   if(Api<Device>("nvmlDeviceGetHandleByIndex_v2")(0,out card)!=0)return;
   var sb=new StringBuilder(128);if(Api<DevName>("nvmlDeviceGetName")(card,sb,128)==0)deviceName=sb.ToString();
   thermal=Api<Temp>("nvmlDeviceGetTemperature");usage=Api<Util>("nvmlDeviceGetUtilizationRates");
  }catch{}
 }
 static void Afterburner(Meter m){
  try{
   using(var file=MemoryMappedFile.OpenExisting("MAHMSharedMemory",MemoryMappedFileRights.Read))
   using(var a=file.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read)){
    if(a.ReadUInt32(0)!=0x4D41484D)return;
    int start=a.ReadInt32(8),count=a.ReadInt32(12),step=a.ReadInt32(16);
    if(start<20||count<1||count>4096||step<1324||start+(long)count*step>a.Capacity)return;
    for(int i=0;i<count;i++){
     long pos=start+(long)i*step;int type=a.ReadInt32(pos+1320);
     float n=a.ReadSingle(pos+1300);if(!(n>=0&&n<=130))continue;
     int val=(int)Math.Round(n);
     if(type==128)m.Chip=Math.Max(val,m.Chip);
     if(type==0&&m.Hot<0)m.Hot=val;
     if(type==48&&m.GPU<0)m.GPU=val;
    }
   }
  }catch{}
 }
 void Wmi(){
  if(DateTime.UtcNow<retry)return;
  retry=DateTime.UtcNow.AddSeconds(60);wmiTemp=wmiGpu=wmiLoad=-1;
  foreach(string kind in new[]{"LibreHardwareMonitor","OpenHardwareMonitor"}){
   var providers=Process.GetProcessesByName(kind);foreach(var p in providers)p.Dispose();if(providers.Length==0)continue;
   try{
    using(var q=new ManagementObjectSearcher(@"root\"+kind,"SELECT Identifier, Name, SensorType, Value FROM Sensor WHERE SensorType='Temperature' OR SensorType='Load'"))
    using(var rows=q.Get()){
     foreach(ManagementObject row in rows)using(row){
      if(row["Value"]==null)continue;
      int v=Convert.ToInt32(row["Value"]);if(v<0||v>130)continue;
      string id=row["Identifier"].ToString().ToLowerInvariant();
      if(id.Contains("cpu")&&id.Contains("temperature"))wmiTemp=Math.Max(v,wmiTemp);
      if(id.Contains("gpu")&&id.Contains("temperature"))wmiGpu=Math.Max(v,wmiGpu);
      if(id.Contains("gpu")&&id.Contains("load")&&row["Name"].ToString().Contains("Core"))wmiLoad=v;
     }
    }
    retry=DateTime.UtcNow.AddSeconds(5);break;
   }catch{}
  }
 }
 public Meter Read(){
  var m=new Meter();ulong i,k,u;
  if(GetSystemTimes(out i,out k,out u)){
   ulong total=k+u;
   if(before!=0&&total>before&&i>=idle)m.CPU=Math.Max(0,Math.Min(100,(int)Math.Round(100.0-100.0*(i-idle)/(total-before))));
   before=total;idle=i;
  }
  Memory mem=new Memory();mem.Size=(uint)Marshal.SizeOf(typeof(Memory));
  if(GlobalMemoryStatusEx(ref mem)){m.RAM=(int)mem.Load;m.Total=mem.Total/1073741824d;m.Used=(mem.Total-mem.Avail)/1073741824d;}
  if(!nvTried)Nvidia();
  if(card!=IntPtr.Zero){
   uint n;Usage load;
   if(thermal!=null&&thermal(card,0,out n)==0&&n<=130)m.Hot=(int)n;
   if(usage!=null&&usage(card,out load)==0&&load.gpu<=100)m.GPU=(int)load.gpu;
  }
  Afterburner(m);
  if(m.Chip<0||m.GPU<0||m.Hot<0){
   Wmi();if(m.Chip<0)m.Chip=wmiTemp;if(m.GPU<0)m.GPU=wmiLoad;if(m.Hot<0)m.Hot=wmiGpu;
  }
  if(m.GPU<0)m.GPU=counters.Poll();m.Device=deviceName;
  return m;
 }
 public void Dispose(){counters.Dispose();if(close!=null)close();if(lib!=IntPtr.Zero)FreeLibrary(lib);}
}
class Running {
 public int Id;
 public string File;
 public long Born;
 public Entry Game;
 public Process Open(){
  var p=Process.GetProcessById(Id);
  if(p.StartTime.ToUniversalTime().Ticks!=Born){p.Dispose();throw new InvalidOperationException();}
  return p;
 }
}
class Watcher {
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(int access,bool inherit,int id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int length);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")]static extern bool GetProcessTimes(IntPtr h,out long begin,out long end,out long kernel,out long user);
 [DllImport("psapi.dll")]static extern bool EnumProcesses([Out]int[] ids,int bytes,out int used);
 int[] ids=new int[8192];
 Dictionary<int,Running> known=new Dictionary<int,Running>();
 Dictionary<int,Tuple<long,ProcessPriorityClass,ProcessPriorityClass>> changed=new Dictionary<int,Tuple<long,ProcessPriorityClass,ProcessPriorityClass>>();
 public List<Running> Poll(Entry[] games){
  int bytes;if(!EnumProcesses(ids,ids.Length*4,out bytes))return new List<Running>();
  var next=new Dictionary<int,Running>();var result=new List<Running>();
  for(int j=0;j<bytes/4;j++){
   int pid=ids[j];Running r;
   if(!known.TryGetValue(pid,out r)){
    r=null;
    var h=OpenProcess(0x1000,false,pid);
    if(h!=IntPtr.Zero)try{
     int size=2048;var sb=new StringBuilder(size);long b,e,k,u;
     if(QueryFullProcessImageName(h,0,sb,ref size)&&GetProcessTimes(h,out b,out e,out k,out u)){
      string path=sb.ToString();var g=games.FirstOrDefault(x=>x.Matches(path));
      if(g!=null)r=new Running{Id=pid,File=path,Born=DateTime.FromFileTimeUtc(b).Ticks,Game=g};
     }
    }finally{CloseHandle(h);}
   }
   next[pid]=r;if(r!=null)result.Add(r);
  }
  known=next;return result;
 }
 public bool Apply(List<Running> active,Func<Entry,int> profile){
  bool ok=true;
  foreach(var pair in changed.ToArray()){
   var game=active.FirstOrDefault(x=>x.Id==pair.Key&&x.Born==pair.Value.Item1);
   if(game!=null&&Priority(profile(game.Game))==pair.Value.Item3)continue;
   try{using(var p=new Running{Id=pair.Key,Born=pair.Value.Item1}.Open())if(p.PriorityClass==pair.Value.Item3)p.PriorityClass=pair.Value.Item2;}catch{}
   changed.Remove(pair.Key);
  }
  foreach(var r in active){
   int mode=profile(r.Game);if(mode==0||changed.ContainsKey(r.Id))continue;
   try{using(var p=r.Open()){
    var old=p.PriorityClass;
    if(old!=ProcessPriorityClass.Normal)continue;
    var desired=Priority(mode);p.PriorityClass=desired;
    changed[r.Id]=Tuple.Create(r.Born,old,desired);
   }}catch{ok=false;}
  }
  return ok;
 }
 static ProcessPriorityClass Priority(int i){return i==1?ProcessPriorityClass.AboveNormal:i==2?ProcessPriorityClass.BelowNormal:ProcessPriorityClass.Normal;}
 public void Clear(){known.Clear();}
 public void Restore(){Apply(new List<Running>(),x=>0);}
}
}
