using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public static class PipelineEndpoints
{
    public const long MaxUploadBytes=256L*1024*1024;
    public static void MapPipeline(this WebApplication app)
    {
        var group=app.MapGroup("/api/pipeline");
        group.AddEndpointFilter(async (ctx,next)=>{
            var http=ctx.HttpContext;
            var permission=http.Request.Path.Value!.EndsWith("/audit")?"settings.read":(HttpMethods.IsGet(http.Request.Method)||http.Request.Path.Value!.EndsWith("/playback"))?"courses.read":"courses.write";
            var denied=await AdminSecurity.Check(http,permission);
            if(denied is not null)return denied;
            http.User=(await http.AuthenticateAsync(AdminSecurity.Scheme)).Principal!;
            return await next(ctx);
        });
        group.MapChunkUploads(); group.MapCourseDirectory(); group.MapCourseClassifications(); group.MapCatalog(); group.MapCourseManagement();
        group.MapGet("/courses",async (TrainingDb db,HttpContext http)=>{
            var query=db.Courses.AsNoTracking().Where(c=>c.OwnerId!=null);
            if(!await IsSystemAdmin(http))query=query.Where(c=>c.OwnerId==AdminSecurity.MemberId(http.User));
            var courses=await query.OrderByDescending(c=>c.Id).ToListAsync();
            var ids=courses.Select(c=>c.Id).ToArray();
            var links=await db.CourseVideos.AsNoTracking().Where(x=>ids.Contains(x.CourseId)).OrderBy(x=>x.Order).Select(x=>new{x.CourseId,x.Video.ActiveMediaId,x.Video.DurationSeconds}).ToListAsync();
            var mediaIds=links.Select(x=>x.ActiveMediaId).Concat(courses.Select(c=>c.ActiveMediaId)).Where(x=>x!=null).Select(x=>x!.Value).Distinct().ToArray();
            var jobs=await db.MediaJobs.AsNoTracking().Where(j=>mediaIds.Contains(j.Id)).ToDictionaryAsync(j=>j.Id);
            return Results.Ok(courses.Select(c=>{
                var linked=links.FirstOrDefault(x=>x.CourseId==c.Id);
                MediaJob? media=null;
                if(linked?.ActiveMediaId is Guid active)jobs.TryGetValue(active,out media);
                else if(linked is null && c.ActiveMediaId is Guid legacy && jobs.TryGetValue(legacy,out var old) && old.VideoId==null)media=old;
                return new{c.Id,c.Name,c.Category,c.Description,c.Published,DurationSeconds=linked?.DurationSeconds??c.DurationSeconds,ActiveMediaId=media?.Id,
                    media=media is null?null:new{media.Id,media.OriginalName,media.State,media.Attempts,media.Error,media.Size,media.Sha256,media.UpdatedUtc}};
            }));
        });
        group.MapPost("/courses",async (NewCourse input,TrainingDb db,HttpContext http)=>{
            var name=input.Name?.Trim();
            if(string.IsNullOrEmpty(name)||name.Length>200||(input.Category?.Length??0)>100||(input.Description?.Length??0)>5000)
                return Results.BadRequest(new{error="請填寫課程名稱（最多 200 字），類別最多 100 字、說明最多 5000 字。"});
            await using var tx=await db.Database.BeginTransactionAsync();
            if(await CourseNames.Exists(db,name))return Results.Conflict(new{error="課程名稱已存在，請使用不同的名稱。"});
            var c=new Course{Name=name,Category=input.Category?.Trim()??"",Description=input.Description?.Trim()??"",Published=false,OwnerId=AdminSecurity.MemberId(http.User)};
            db.Courses.Add(c);await db.SaveChangesAsync();
            db.PipelineAudits.Add(Audit(http,"course.created",c.Id,c.Id.ToString(),"",JsonSerializer.Serialize(new{c.Name,c.Category,c.Published}),"建立課程"));
            await db.SaveChangesAsync();await tx.CommitAsync();
            return Results.Created($"/api/pipeline/courses/{c.Id}",new{c.Id,c.Name,c.Published});
        });
        group.MapPost("/courses/{id:int}/media",Upload);
        group.MapPost("/courses/{id:int}/retry",async(int id,TrainingDb db,HttpContext http)=>{
            var c=await AccessibleCourse(id,db,http);if(c is null)return Results.NotFound();
            var current=await db.CourseVideos.Where(x=>x.CourseId==id).OrderBy(x=>x.Order).Select(x=>x.Video.ActiveMediaId).FirstOrDefaultAsync();
            var job=await db.MediaJobs.AsNoTracking().FirstOrDefaultAsync(j=>j.Id==(current??c.ActiveMediaId));
            if(current is null && job?.VideoId!=null)return Results.NotFound();
            if(job is null)return Results.NotFound();
            await using var tx=await db.Database.BeginTransactionAsync();
            var changed=await db.MediaJobs.Where(j=>j.Id==job.Id && j.State=="Failed")
                .ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,"Queued").SetProperty(j=>j.Failures,0).SetProperty(j=>j.Error,(string?)null).SetProperty(j=>j.NextAttemptUtc,DateTime.UtcNow));
            if(changed==0)return Results.Conflict(new{error="只有轉碼失敗的教材可以重新排程。"});
            db.PipelineAudits.Add(Audit(http,"media.retry",id,job.Id.ToString(),"Failed","Queued","管理員重新排程"));
            await db.SaveChangesAsync();await tx.CommitAsync();return Results.Accepted();
        });
        group.MapPost("/courses/{id:int}/playback",async(int id,TrainingDb db,HttpContext http,IConfiguration config)=>{
            var c=await AccessibleCourse(id,db,http);if(c is null)return Results.NotFound();
            var linked=await db.CourseVideos.Where(x=>x.CourseId==id).OrderBy(x=>x.Order).Select(x=>(int?)x.VideoId).FirstOrDefaultAsync();
            if(linked!=null)return await CatalogEndpoints.Playback(id,linked.Value,db,http,config);
            var media=await db.MediaJobs.AsNoTracking().FirstOrDefaultAsync(j=>j.Id==c.ActiveMediaId && j.State=="Ready");
            if(media?.VideoId!=null)return Results.NotFound();
            if(media?.OutputVersion is null)return Results.Conflict(new{error="影片尚未轉碼完成，暫時無法播放。"});
            var token=GrantTokens.New();var expires=DateTime.UtcNow.AddMinutes(15);
            db.PlaybackGrants.Add(new(){TokenHash=GrantTokens.Hash(token),MediaId=media.Id,OutputVersion=media.OutputVersion,UserId=AdminSecurity.MemberId(http.User)!.Value,
                SessionId=http.User.FindFirst("session_id")?.Value??"legacy",ExpiresUtc=expires});
            db.PipelineAudits.Add(Audit(http,"media.authorized",id,media.Id.ToString(),"","15-minute admin preview","授權管理員預覽"));
            await db.SaveChangesAsync();
            return Results.Ok(new{url=$"{(config["Media:PublicBaseUrl"]??"http://localhost:5082").TrimEnd('/')}/hls/{media.Id:D}/master.m3u8?token={token}",expiresUtc=expires});
        });
        group.MapGet("/audit",async (TrainingDb db)=>Results.Ok(await db.PipelineAudits.AsNoTracking().OrderByDescending(a=>a.Id).Take(200).ToListAsync()));
    }
    static Task<IResult> Upload(int id,HttpContext http,TrainingDb db,MediaStorage storage)=>UploadCore(id,false,http,db,storage);
    public static Task<IResult> UploadVideo(int id,HttpContext http,TrainingDb db,MediaStorage storage)=>UploadCore(id,true,http,db,storage);
    internal static Task<IResult> UploadAssembled(int id,IFormFile file,Guid uploadId,HttpContext http,TrainingDb db,MediaStorage storage)=>UploadCore(id,true,http,db,storage,file,uploadId);
    static async Task<IResult> UploadCore(int id,bool catalog,HttpContext http,TrainingDb db,MediaStorage storage,IFormFile? supplied=null,Guid? uploadId=null)
    {
        var course=catalog?null:await AccessibleCourse(id,db,http);
        var video=catalog?await CatalogEndpoints.AccessibleVideo(id,db,http):null;
        if(catalog?video is null:course is null)return Results.NotFound();
        if(!catalog && course!.ActiveMediaId!=null){
            var linked=await db.MediaJobs.Where(j=>j.Id==course.ActiveMediaId).Select(j=>j.VideoId).FirstOrDefaultAsync();
            if(linked!=null)return await UploadCore(linked.Value,true,http,db,storage);
        }
        var activeMediaId=catalog?video!.ActiveMediaId:course!.ActiveMediaId;
        if(supplied==null&&!http.Request.HasFormContentType)return Results.BadRequest(new{error="請使用檔案上傳表單。"});
        IFormCollection form;
        try {form=supplied==null?await http.Request.ReadFormAsync(http.RequestAborted):new FormCollection(new Dictionary<string,Microsoft.Extensions.Primitives.StringValues>());}catch(InvalidDataException){return Results.BadRequest(new{error="影片不得超過 256 MiB。"});}
        var file=supplied??form.Files.GetFile("file");
        var extension=Path.GetExtension(file?.FileName??"").ToLowerInvariant();
        if(file is null || file.Length<=0 || file.Length>(supplied==null?MaxUploadBytes:ChunkUploadEndpoints.MaxFileSize) || !new[]{".mp4",".mov",".webm"}.Contains(extension))
            return Results.BadRequest(new{error="請上傳 MP4、MOV 或 WebM 影片，大小介於 1 byte 至 256 MiB。"});
        if(await db.MediaJobs.AnyAsync(j=>j.Id==activeMediaId && (j.State=="Queued"||j.State=="Processing"||j.State=="RetryPending")))
            return Results.Conflict(new{error="此課程已有影片等待處理，請等待完成。"});
        var job=new MediaJob{Id=uploadId??Guid.NewGuid(),CourseId=catalog?null:id,VideoId=catalog?id:null,UploadedBy=AdminSecurity.MemberId(http.User)!.Value,Size=file.Length,OriginalName=catalog?video!.Code+extension:Path.GetFileName(file.FileName)};
        if(job.OriginalName.Length>240)return Results.BadRequest(new{error="檔名過長，請縮短檔名。"});
        var path=storage.Source(job.Id);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var committed=false;
        try {
            await using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)) await file.CopyToAsync(output,http.RequestAborted);
            await using(var input=File.OpenRead(path)){
                var header=new byte[188*5];var count=await input.ReadAtLeastAsync(header,header.Length,throwOnEndOfStream:false,cancellationToken:http.RequestAborted);
                if(!MediaContainerHeader.IsSupported(header.AsSpan(0,count)))return Results.BadRequest(new{error="檔案內容不是支援的影片格式。"});
                input.Position=0;job.Sha256=Convert.ToHexString(await SHA256.HashDataAsync(input,http.RequestAborted));
            }
            await using var tx=await db.Database.BeginTransactionAsync();
            var changed=catalog
                ? await db.VideoMaterials.Where(v=>v.Id==id && v.ActiveMediaId==activeMediaId).ExecuteUpdateAsync(s=>s.SetProperty(v=>v.ActiveMediaId,job.Id))
                : await db.Courses.Where(c=>c.Id==id && c.ActiveMediaId==activeMediaId).ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ActiveMediaId,job.Id));
            if(changed==0)return Results.Conflict(new{error="影片已由其他操作更新，請重新整理。"});
            db.MediaJobs.Add(job);
            db.PipelineAudits.Add(Audit(http,"media.uploaded",catalog?null:id,job.Id.ToString(),activeMediaId?.ToString()??"",JsonSerializer.Serialize(new{job.OriginalName,job.Size,job.Sha256}),"上傳並加入轉碼佇列"));
            await db.SaveChangesAsync();await tx.CommitAsync();committed=true;
            return Results.Accepted($"/api/pipeline/courses",new{job.Id,job.State,job.Sha256,job.Size});
        } finally {if(!committed && File.Exists(path))File.Delete(path);}
    }
    public static async Task<bool> IsSystemAdmin(HttpContext http)
    {
        var roles=http.RequestServices.GetRequiredService<AdminRoleStore>();
        var config=http.RequestServices.GetRequiredService<IConfiguration>();
        var p=await roles.GetPermissions(AdminSecurity.MemberId(http.User)!.Value,http.User.FindFirst(System.Security.Claims.ClaimTypes.Email)!.Value,AdminSecurity.BootstrapEmail(config));
        return p.Contains("roles.manage");
    }
    public static async Task<Course?> AccessibleCourse(int id,TrainingDb db,HttpContext http)
    {
        var course=await db.Courses.AsNoTracking().FirstOrDefaultAsync(c=>c.Id==id && c.OwnerId!=null);
        return course is not null && (course.OwnerId==AdminSecurity.MemberId(http.User)||await IsSystemAdmin(http))?course:null;
    }
    public static PipelineAudit Audit(HttpContext http,string action,int? courseId,string target,string before,string after,string reason,string result="success") => new(){
        ActorId=AdminSecurity.MemberId(http.User),Action=action,CourseId=courseId,Target=target,Before=before,After=after,Reason=reason,Result=result,
        SourceIp=http.Connection.RemoteIpAddress?.ToString()??"",CorrelationId=http.TraceIdentifier};
}
public sealed record NewCourse(string? Name,string? Category,string? Description);

