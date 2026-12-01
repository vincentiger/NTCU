using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;

// Durable tombstones are committed before any irreversible filesystem operation.
public static class MediaCleanup {
 public static async Task Sweep(TrainingDb db,MediaStorage storage,CancellationToken ct=default){
  var now=DateTime.UtcNow;
  var jobs=await db.MediaJobs.AsNoTracking().Where(j=>j.State=="DeletePending"&&j.NextAttemptUtc<=now&&(j.LeaseUntilUtc==null||j.LeaseUntilUtc<now)).OrderBy(j=>j.UpdatedUtc).Take(20).ToListAsync(ct);
  foreach(var job in jobs){
   try{
    Delete(storage,storage.Source(job.Id));Delete(storage,Path.Combine(storage.Root,"hls",job.Id.ToString()));
    Delete(storage,Path.Combine(storage.Root,"hls",job.Id.ToString("N")));
    await db.MediaJobs.Where(j=>j.Id==job.Id&&j.State=="DeletePending").ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,"Deleted").SetProperty(j=>j.OutputVersion,(string?)null).SetProperty(j=>j.Error,(string?)null).SetProperty(j=>j.UpdatedUtc,now),ct);
   }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){await db.MediaJobs.Where(j=>j.Id==job.Id&&j.State=="DeletePending").ExecuteUpdateAsync(s=>s.SetProperty(j=>j.Error,"檔案清理暫未完成，背景重試。").SetProperty(j=>j.NextAttemptUtc,DateTime.UtcNow.AddSeconds(30)).SetProperty(j=>j.UpdatedUtc,DateTime.UtcNow),ct);}
  }
  var uploads=Path.Combine(storage.Root,"uploads");if(!Directory.Exists(uploads))return;
  foreach(var dir in Directory.EnumerateDirectories(uploads)){
   ct.ThrowIfCancellationRequested();if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;var meta=Path.Combine(dir,"session.json");if(!File.Exists(meta))continue;
   try{
        using var json=JsonDocument.Parse(await File.ReadAllTextAsync(meta,ct));if(!json.RootElement.TryGetProperty("VideoId",out var property)||!property.TryGetInt32(out var videoId))continue;
    if(await db.VideoMaterials.AnyAsync(v=>v.Id==videoId,ct))continue;
    using var gate=new FileStream(Path.Combine(dir,"lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    if(await db.VideoMaterials.AnyAsync(v=>v.Id==videoId,ct))continue;
    foreach(var file in Directory.EnumerateFiles(dir).Where(f=>Path.GetFileName(f)!="lock"))Delete(storage,file);
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(JsonException){}
  }
 }
 static void Delete(MediaStorage storage,string target){
  var root=Path.GetFullPath(storage.Root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  var full=Path.GetFullPath(target);if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("Cleanup target is outside media storage.");
  var ancestor=Path.GetDirectoryName(full);while(ancestor!=null&&ancestor.StartsWith(root,StringComparison.OrdinalIgnoreCase)){if(Directory.Exists(ancestor)&&(File.GetAttributes(ancestor)&FileAttributes.ReparsePoint)!=0)throw new IOException("Cleanup does not follow parent directory links.");ancestor=Path.GetDirectoryName(ancestor);}
  if(!File.Exists(full)&&!Directory.Exists(full))return;
  if((File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)throw new IOException("Cleanup does not follow filesystem links.");
  if(File.Exists(full)){File.Delete(full);return;}
  foreach(var child in Directory.EnumerateFileSystemEntries(full))Delete(storage,child);
  Directory.Delete(full);
 }
}
