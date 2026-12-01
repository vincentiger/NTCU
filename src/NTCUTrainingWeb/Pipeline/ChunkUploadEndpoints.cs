using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;

// Durable, sequential chunks. A per-session file lock serializes writes and finalization.
public static class ChunkUploadEndpoints {
 public const int ChunkSize=8*1024*1024;
 public const long MaxFileSize=10L*1024*1024*1024;
 public sealed record StartInput(string Name,long Size);
 public sealed record Session(int Owner,int VideoId,string Name,long Size,DateTime Expires);
 public static void MapChunkUploads(this RouteGroupBuilder parent){
  var g=parent.MapGroup("/videos/{id:int}/uploads");
  g.MapPost("",async(int id,StartInput input,HttpContext h,TrainingDb db,MediaStorage storage)=>{
   if(await CatalogEndpoints.AccessibleVideo(id,db,h)==null)return Results.NotFound();
   if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Length>240||input.Size<=0||input.Size>MaxFileSize||!new[]{".mp4",".mov",".webm"}.Contains(Path.GetExtension(input.Name).ToLowerInvariant()))return Results.BadRequest(new{error="請選擇 10 GiB 以內的 MP4、MOV 或 WebM 影片。"});
   var root=Path.Combine(storage.Root,"uploads");Directory.CreateDirectory(root);
   // Reclaim expired sessions only while holding their lock; never touch active uploads.
   foreach(var folder in Directory.EnumerateDirectories(root).Take(100))try{using var cleanup=new FileStream(Path.Combine(folder,"lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);var meta=JsonSerializer.Deserialize<Session>(await File.ReadAllTextAsync(Path.Combine(folder,"session.json")));if(meta?.Expires<DateTime.UtcNow)foreach(var f in Directory.EnumerateFiles(folder).Where(f=>Path.GetFileName(f)!="lock"))File.Delete(f);}catch(IOException){}catch(JsonException){}
   var token=Guid.NewGuid();var dir=Path.Combine(root,token.ToString("N"));Directory.CreateDirectory(dir);
   await File.WriteAllTextAsync(Path.Combine(dir,"session.json"),JsonSerializer.Serialize(new Session(AdminSecurity.MemberId(h.User)!.Value,id,Path.GetFileName(input.Name),input.Size,DateTime.UtcNow.AddDays(7))));
   return Results.Ok(new{uploadId=token,chunkSize=ChunkSize,size=input.Size});
  });
  g.MapGet("/{token:guid}",(int id,Guid token,HttpContext h,TrainingDb db,MediaStorage storage)=>WithSession(id,token,h,db,storage,async(s,dir)=>{
   if(await db.MediaJobs.AnyAsync(x=>x.Id==token&&x.VideoId==id))return Results.Ok(new{completed=true,received=Count(s),chunkSize=ChunkSize});
   var received=Received(dir,s);var hashes=new List<string>();for(int i=0;i<received;i++){var hashFile=Path.Combine(dir,i+".sha");if(File.Exists(hashFile))hashes.Add(await File.ReadAllTextAsync(hashFile));else{await using var part=File.OpenRead(Path.Combine(dir,i+".part"));hashes.Add(Convert.ToHexString(await SHA256.HashDataAsync(part)));}}
   return Results.Ok(new{completed=false,received,chunkSize=ChunkSize,hashes});
  }));
  g.MapPost("/{token:guid}/chunks/{index:int}",(int id,Guid token,int index,HttpContext h,TrainingDb db,MediaStorage storage)=>WithSession(id,token,h,db,storage,async(s,dir)=>{
   if(await db.MediaJobs.AnyAsync(x=>x.Id==token))return Results.Conflict(new{error="此影片已完成上傳。"});
   if(index<0||index>=Count(s))return Results.BadRequest(new{error="分段編號無效。"});
   var expected=Math.Min(ChunkSize,s.Size-(long)index*ChunkSize);
   if(h.Request.ContentLength!=expected)return Results.BadRequest(new{error="分段長度不符。"});
   var hash=h.Request.Headers["X-Chunk-SHA256"].ToString();if(hash.Length!=64||!hash.All(Uri.IsHexDigit))return Results.BadRequest(new{error="缺少分段校驗碼。"});
   var received=Received(dir,s);if(index>received)return Results.Conflict(new{error="請依序上傳分段。"});
   var target=Path.Combine(dir,index+".part");var temp=Path.Combine(dir,"pending");
   try{await using(var output=File.Create(temp)){var buffer=new byte[81920];long total=0;int n;while((n=await h.Request.Body.ReadAsync(buffer,h.RequestAborted))>0){total+=n;if(total>expected)return Results.BadRequest(new{error="分段過大。"});await output.WriteAsync(buffer.AsMemory(0,n),h.RequestAborted);}if(total!=expected)return Results.BadRequest(new{error="分段未傳完整。"});}
    await using(var input=File.OpenRead(temp)){var actual=Convert.ToHexString(await SHA256.HashDataAsync(input,h.RequestAborted));if(!actual.Equals(hash,StringComparison.OrdinalIgnoreCase))return Results.BadRequest(new{error="分段校驗失敗，請重試。"});}
    if(File.Exists(target)){await using var previous=File.OpenRead(target);var previousHash=Convert.ToHexString(await SHA256.HashDataAsync(previous));if(!previousHash.Equals(hash,StringComparison.OrdinalIgnoreCase))return Results.Conflict(new{error="已上傳分段與所選檔案不同，請重新開始。"});}else File.Move(temp,target);
    await File.WriteAllTextAsync(Path.Combine(dir,index+".sha"),hash);
    return Results.Ok(new{received=Received(dir,s)});
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }));
  g.MapPost("/{token:guid}/complete",(int id,Guid token,HttpContext h,TrainingDb db,MediaStorage storage)=>WithSession(id,token,h,db,storage,async(s,dir)=>{
   var existing=await db.MediaJobs.SingleOrDefaultAsync(x=>x.Id==token&&x.VideoId==id);if(existing!=null)return Results.Ok(new{existing.Id,existing.State});
   if(Received(dir,s)!=Count(s))return Results.BadRequest(new{error="影片尚未上傳完整。"});
   var merged=Path.Combine(dir,"assembled");
   try{await using(var output=File.Create(merged))for(int i=0;i<Count(s);i++){await using var part=File.OpenRead(Path.Combine(dir,i+".part"));await part.CopyToAsync(output,h.RequestAborted);}
    if(File.Exists(storage.Source(token)))File.Delete(storage.Source(token)); // Recover an uncommitted file left by a process interruption.
    IResult result;await using(var input=File.OpenRead(merged)){var file=new FormFile(input,0,s.Size,"file",s.Name);result=await PipelineEndpoints.UploadAssembled(id,file,token,h,db,storage);}
    if(result is IStatusCodeHttpResult status&&status.StatusCode<400)foreach(var part in Directory.EnumerateFiles(dir,"*.part"))File.Delete(part);
    return result;
   }finally{if(File.Exists(merged))File.Delete(merged);}
  }));
  g.MapPost("/{token:guid}/cancel",(int id,Guid token,HttpContext h,TrainingDb db,MediaStorage storage)=>WithSession(id,token,h,db,storage,(s,dir)=>{foreach(var file in Directory.EnumerateFiles(dir).Where(x=>Path.GetFileName(x)!="lock"))File.Delete(file);return Task.FromResult<IResult>(Results.Ok());}));
 }
 static int Count(Session s)=>(int)((s.Size+ChunkSize-1)/ChunkSize);
 static int Received(string dir,Session s){int i=0;while(i<Count(s)&&File.Exists(Path.Combine(dir,i+".part")))i++;return i;}
 static async Task<IResult> WithSession(int id,Guid token,HttpContext h,TrainingDb db,MediaStorage storage,Func<Session,string,Task<IResult>> action){
  if(await CatalogEndpoints.AccessibleVideo(id,db,h)==null)return Results.NotFound();var dir=Path.Combine(storage.Root,"uploads",token.ToString("N"));var path=Path.Combine(dir,"session.json");if(!File.Exists(path))return Results.NotFound();
  FileStream? gate=null;
  for(int attempt=0;gate==null;attempt++){
   h.RequestAborted.ThrowIfCancellationRequested();
   try{gate=new FileStream(Path.Combine(dir,"lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
   catch(IOException ex) when((ex.HResult&0xffff) is 32 or 33){
    if(attempt>=30){h.Response.Headers["Retry-After"]="1";return Results.Conflict(new{error="此上傳仍在處理，請稍後重試。"});}
    await Task.Delay(100,h.RequestAborted);
   }
  }
  await using(gate){if(!File.Exists(path))return Results.NotFound();var session=JsonSerializer.Deserialize<Session>(await File.ReadAllTextAsync(path));if(session==null||session.Owner!=AdminSecurity.MemberId(h.User)||session.VideoId!=id)return Results.NotFound();if(session.Expires<DateTime.UtcNow)return Results.BadRequest(new{error="上傳已超過 7 天，請重新開始。"});return await action(session,dir);}
 }
}
