using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
namespace NTCUTrainingWeb;

public sealed record MediaProgress(string Stage,double Percent,int DurationSeconds=0,bool DirectReady=false);
public sealed record MediaInspection(string VideoCodec,string PixelFormat,string AudioCodec,int Width,int Height,double Duration,string Format,string Profile,int Level,int VideoTracks,int AudioTracks,string ColorTransfer,int AudioChannels=2) {
 public bool VideoCopyCompatible => VideoCodec=="h264" && PixelFormat=="yuv420p";
 public bool AudioCopyCompatible => (AudioCodec=="aac"&&AudioChannels is >=1 and <=2)||AudioCodec=="";
 public bool CopyCompatible => VideoCopyCompatible && AudioCopyCompatible;
 public bool DirectCompatible => CopyCompatible && VideoTracks==1 && AudioTracks<=1 && Format.Split(',').Contains("mp4") && Level<=52 && Profile is "Baseline" or "Constrained Baseline" or "Main" or "High";
}
public sealed class MediaProcess(IConfiguration config,Action<MediaProcessMetrics>? metrics=null) {
 public async Task<string> Run(string executable,IEnumerable<string> arguments,CancellationToken ct,Func<double,Task>? progress=null,double duration=0){
  var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var arg in arguments)info.ArgumentList.Add(arg);
  var started=Stopwatch.StartNew();using var process=Process.Start(info)??throw new IOException("無法啟動媒體工具。");
  var metricsHandle=metrics==null?IntPtr.Zero:process.Handle;
  using var done=CancellationTokenSource.CreateLinkedTokenSource(ct);
  long last=Stopwatch.GetTimestamp(),lastUs=-1;bool stalled=false;
  var errors=DrainErrors(process.StandardError);
  var output=new System.Text.StringBuilder();
  var reading=Task.Run(async()=>{while(await process.StandardOutput.ReadLineAsync(done.Token) is {} line){
   if(progress==null){if(output.Length<1024*1024)output.AppendLine(line);}
   else if(line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out var us)){if(us>lastUs){lastUs=us;Interlocked.Exchange(ref last,Stopwatch.GetTimestamp());}await progress(duration>0?Math.Clamp(us/1000000d/duration*100,0,100):0);}
  }},CancellationToken.None);
  var watchdog=Task.Run(async()=>{while(!done.IsCancellationRequested){await Task.Delay(1000,done.Token);if(Stopwatch.GetElapsedTime(Interlocked.Read(ref last)).TotalSeconds>Math.Max(5,config.GetValue("Media:Processing:StallSeconds",300))){stalled=true;done.Cancel();break;}}},CancellationToken.None);
  try{await process.WaitForExitAsync(done.Token);await reading;var error=await errors;if(process.ExitCode!=0)throw new InvalidDataException("影片驗證或處理失敗，請檢查檔案完整性與影音編碼。" );return output.ToString();}
  catch(OperationCanceledException) when(stalled&&!ct.IsCancellationRequested){throw new TimeoutException("媒體處理無進度，保留已完成階段供重試。");}
  finally{done.Cancel();if(!process.HasExited)process.Kill(true);await process.WaitForExitAsync();metrics?.Invoke(MediaMetrics.Capture(metricsHandle,started.Elapsed.TotalSeconds,Path.GetFileName(executable)));try{await reading;}catch(OperationCanceledException){}try{await watchdog;}catch(OperationCanceledException){}await errors;}
 }
 static async Task<string> DrainErrors(StreamReader reader){var text=new System.Text.StringBuilder();var buffer=new char[2048];int count;while((count=await reader.ReadAsync(buffer))>0)if(text.Length<8192)text.Append(buffer,0,Math.Min(count,8192-text.Length));return text.ToString();}
 public async Task<MediaInspection> Inspect(string file,CancellationToken ct){
  var text=await Run(config["Media:FfprobePath"]??"ffprobe",new[]{"-v","error","-protocol_whitelist","file,pipe","-show_streams","-show_format","-of","json",file},ct);
  using var doc=JsonDocument.Parse(text);var streams=doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();var v=streams.FirstOrDefault(x=>x.GetProperty("codec_type").GetString()=="video");if(v.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("影片沒有影像軌。");
  string S(JsonElement e,string key)=>e.TryGetProperty(key,out var val)?val.ToString():"";
  int N(JsonElement e,string key)=>int.TryParse(S(e,key),out var n)?n:0;
  var format=doc.RootElement.GetProperty("format");if(!double.TryParse(S(format,"duration"),NumberStyles.Float,CultureInfo.InvariantCulture,out var duration)||!double.IsFinite(duration)||duration<=0||duration>86400)throw new InvalidDataException("影片長度無效。");
  var a=streams.FirstOrDefault(x=>x.GetProperty("codec_type").GetString()=="audio");
  return new(S(v,"codec_name"),S(v,"pix_fmt"),a.ValueKind==JsonValueKind.Object?S(a,"codec_name"):"",N(v,"width"),N(v,"height"),duration,S(format,"format_name"),S(v,"profile"),N(v,"level"),streams.Count(x=>S(x,"codec_type")=="video"),streams.Count(x=>S(x,"codec_type")=="audio"),S(v,"color_transfer"),a.ValueKind==JsonValueKind.Object?N(a,"channels"):0);
 }
}
