using System.Runtime.InteropServices;
namespace NTCUTrainingWeb;
public sealed record MediaProcessMetrics(string Tool,double Seconds,double CpuSeconds,long PeakWorkingSet,ulong? ReadBytes,ulong? WriteBytes);
public static class MediaMetrics {
 [StructLayout(LayoutKind.Sequential)] struct Counters {public ulong ReadOperations,WriteOperations,OtherOperations,ReadBytes,WriteBytes,OtherBytes;}
 [StructLayout(LayoutKind.Sequential)] struct Memory {public uint Size,PageFaults;public nuint PeakWorkingSet,WorkingSet,PeakPaged,Paged,PeakNonpaged,Nonpaged,PageFile,PeakPageFile;}
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetProcessIoCounters(IntPtr process,out Counters counters);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetProcessTimes(IntPtr process,out long created,out long exited,out long kernel,out long user);
 [DllImport("psapi.dll",SetLastError=true)] static extern bool GetProcessMemoryInfo(IntPtr process,ref Memory memory,uint size);
 public static MediaProcessMetrics Capture(IntPtr handle,double seconds,string tool){
  if(!OperatingSystem.IsWindows())return new(tool,seconds,0,0,null,null);
  var memory=new Memory{Size=(uint)Marshal.SizeOf<Memory>()};GetProcessMemoryInfo(handle,ref memory,memory.Size);GetProcessTimes(handle,out _,out _,out var kernel,out var user);var ok=GetProcessIoCounters(handle,out var io);
  return new(tool,seconds,(kernel+user)/10000000d,(long)memory.PeakWorkingSet,ok?io.ReadBytes:null,ok?io.WriteBytes:null);
 }
}
