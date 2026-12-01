using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
namespace NTCUTrainingWeb;

public sealed class HlsTranscoder(MediaStorage storage,IConfiguration config) {

 public async Task<int> ConvertAsync(MediaJob job,CancellationToken ct,Func<MediaProgress,Task>? report=null,Action<MediaProcessMetrics>? metrics=null){
  var output=storage.Output(job.Id,job.LeaseToken!);Directory.CreateDirectory(output);
  var tool=new MediaProcess(config,metrics);var source=storage.Source(job.Id);
  var encoding=MediaEncoding.Resolve(config);var plan=encoding.Plan+"-aac-stereo-v1";
  // Hash the real immutable source rather than trusting an old database value.
  string hash;await using(var input=File.OpenRead(source))hash=Convert.ToHexString(await SHA256.HashDataAsync(input,ct));
  if(!string.IsNullOrEmpty(job.Sha256)&&!hash.Equals(job.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("來源檔案校驗碼不符。");
  async Task Emit(string stage,double percent,MediaInspection? i=null,bool direct=false){if(report!=null)await report(new(stage,percent,i==null?0:(int)Math.Ceiling(i.Duration),direct));}
  await Emit("Validating",0);
  var inspection=await tool.Inspect(source,ct);
  if(inspection.ColorTransfer is "smpte2084" or "arib-std-b67")throw new InvalidDataException("HDR 影片需另行驗證色彩處理，目前不自動轉為 SDR。");
  var identity=new Checkpoint(plan,hash,inspection);
  var previous=FindCheckpoint(job,identity);var complete=FindCompleted(job,identity);
  if(complete!=output&&File.Exists(Path.Combine(output,"complete.json")))File.Delete(Path.Combine(output,"complete.json"));
  if(previous==null){
   await tool.Run(config["Media:FfmpegPath"]??"ffmpeg",new[]{"-nostdin","-v","error","-xerror","-err_detect","explode","-protocol_whitelist","file,pipe","-i",source,"-map","0:v:0","-map","0:a:0?","-progress","pipe:1","-nostats","-f","null","-"},ct,p=>Emit("Validating",p),inspection.Duration);
   await WriteCheckpoint(output,identity,ct);
  }else await WriteCheckpoint(output,identity,ct);
  // This release publishes HLS only; original-file playback is not enabled here.
  var direct=false;
  await Emit(direct?"DirectReady":"Validated",100,inspection,direct);
  // A published checkpoint is reusable only when every recorded output hash still matches.
  if(complete!=null){foreach(var file in Directory.EnumerateFiles(complete).Where(f=>Path.GetFileName(f)!="validated.json")){var target=Path.Combine(output,Path.GetFileName(file));if(file!=target)File.Copy(file,target,true);}await Emit("HlsReady",100,inspection,direct);return OutputDuration(output);}
  var stage=inspection.CopyCompatible?"Packaging":inspection.VideoCopyCompatible?"AudioTranscoding":"Transcoding";await Emit(stage,0,inspection,direct);
  var args=new List<string>{"-nostdin","-hide_banner","-loglevel","error","-y","-protocol_whitelist","file,pipe","-i",source,"-map","0:v:0","-map","0:a:0?"};
  if(inspection.VideoCopyCompatible)args.AddRange(new[]{"-c:v","copy"});
  else args.AddRange(encoding.Arguments);
  args.AddRange(inspection.AudioCopyCompatible?new[]{"-c:a","copy"}:new[]{"-c:a","aac","-ac","2","-b:a","192k"});
  // Do not assert independent_segments for arbitrary source GOPs copied without validation.
  args.AddRange(new[]{"-progress","pipe:1","-nostats","-f","hls","-hls_time","4","-hls_playlist_type","vod","-hls_segment_filename",Path.Combine(output,"original_%05d.ts"),Path.Combine(output,"original.m3u8")});
  await tool.Run(config["Media:FfmpegPath"]??"ffmpeg",args,ct,p=>Emit(stage,p,inspection,direct),inspection.Duration);
  var playlist=await File.ReadAllTextAsync(Path.Combine(output,"original.m3u8"),ct);
  if(!playlist.Contains("#EXT-X-ENDLIST"))throw new InvalidDataException("串流封裝尚未完整。");
  await File.WriteAllTextAsync(Path.Combine(output,"master.m3u8"),"#EXTM3U\n#EXT-X-VERSION:3\n#EXT-X-STREAM-INF:BANDWIDTH="+Math.Max(1,(long)(Directory.EnumerateFiles(output,"*.ts").Sum(f=>new FileInfo(f).Length)*8/inspection.Duration))+"\noriginal.m3u8\n",ct);
  var manifest=new Dictionary<string,string>();foreach(var file in Directory.EnumerateFiles(output).Where(f=>f.EndsWith(".ts")||f.EndsWith(".m3u8"))){await using var input=File.OpenRead(file);manifest[Path.GetFileName(file)]=Convert.ToHexString(await SHA256.HashDataAsync(input,ct));}
  await File.WriteAllTextAsync(Path.Combine(output,"complete.tmp"),JsonSerializer.Serialize(manifest),ct);File.Move(Path.Combine(output,"complete.tmp"),Path.Combine(output,"complete.json"),true);
  await Emit("HlsReady",100,inspection,direct);return OutputDuration(output);
 }
 static int OutputDuration(string output){
  var seconds=File.ReadLines(Path.Combine(output,"original.m3u8")).Where(l=>l.StartsWith("#EXTINF:")).Sum(l=>double.Parse(l[8..].TrimEnd(','),System.Globalization.CultureInfo.InvariantCulture));
  if(!double.IsFinite(seconds)||seconds<=0||seconds>86400)throw new InvalidDataException("串流播放長度無效。");
  return (int)Math.Ceiling(seconds);
 }
 static bool IsMp4(string path){using var input=File.OpenRead(path);var header=new byte[12];return input.Read(header)==12&&System.Text.Encoding.ASCII.GetString(header,4,4)=="ftyp"&&new[]{"isom","iso2","mp41","mp42","avc1","M4V ","MSNV","iso5","iso6"}.Contains(System.Text.Encoding.ASCII.GetString(header,8,4));}
 sealed record Checkpoint(string Plan,string Hash,MediaInspection Inspection);
 static async Task WriteCheckpoint(string path,Checkpoint value,CancellationToken ct){await File.WriteAllTextAsync(Path.Combine(path,"validated.tmp"),JsonSerializer.Serialize(value),ct);File.Move(Path.Combine(path,"validated.tmp"),Path.Combine(path,"validated.json"),true);}
 IEnumerable<string> Candidates(MediaJob job){var parent=Path.GetDirectoryName(storage.Output(job.Id,job.LeaseToken!))!;return Directory.Exists(parent)?Directory.EnumerateDirectories(parent).Where(d=>Guid.TryParseExact(Path.GetFileName(d),"N",out _)&&!File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint)):[];}
 bool Matches(string dir,Checkpoint value){try{return JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(Path.Combine(dir,"validated.json")))==value;}catch(IOException){return false;}catch(JsonException){return false;}}
  bool Validated(string dir,Checkpoint value){try{var old=JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(Path.Combine(dir,"validated.json")));return old!=null&&old.Plan.StartsWith("original-v2-",StringComparison.Ordinal)&&old.Hash==value.Hash&&old.Inspection==value.Inspection;}catch(IOException){return false;}catch(JsonException){return false;}}
 string? FindCheckpoint(MediaJob job,Checkpoint value)=>Candidates(job).FirstOrDefault(d=>Validated(d,value));
 string? FindCompleted(MediaJob job,Checkpoint value){foreach(var dir in Candidates(job)){if(!Matches(dir,value))continue;try{var files=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dir,"complete.json")));if(files==null||!files.ContainsKey("master.m3u8")||!files.ContainsKey("original.m3u8"))continue;bool valid=true;foreach(var item in files){if(Path.GetFileName(item.Key)!=item.Key){valid=false;break;}using var f=File.OpenRead(Path.Combine(dir,item.Key));if(Convert.ToHexString(SHA256.HashData(f))!=item.Value){valid=false;break;}}if(valid)return dir;}catch(IOException){}catch(JsonException){}}return null;}
}



