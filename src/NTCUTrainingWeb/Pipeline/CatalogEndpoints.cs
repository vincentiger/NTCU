using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;

public class CourseDraft
{
    public bool AutoCode {get;set;} public string CategoryCode {get;set;}="00"; public string SubcategoryCode {get;set;}="X";
    public bool Published {get;set;}
    public bool Archived {get;set;}
    public int Revision {get;set;}
    public int Id {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public int Types {get;set;}=4;
    public decimal Hours {get;set;}
    public string Classroom {get;set;}="N";
    public string Instructor {get;set;}="";
    public string Description {get;set;}="";
    public int Capacity {get;set;}
    public string Organizer {get;set;}="";
    public string Category {get;set;}="";
    public string Subcategory {get;set;}="";
    public string Tag {get;set;}="";
    public DateTime? PublishDate {get;set;}
    public DateTime? RegistrationDeadline {get;set;}
    public DateTime? StartsAt {get;set;}
    public DateTime? EndsAt {get;set;}
    public int[] VideoIds {get;set;}=[];
    public static CourseDraft From(Course c,int[] ids) => new(){Published=c.Published,Archived=c.Archived,Revision=c.Revision,Id=c.Id,Code=c.Code??$"LEGACY-{c.Id}",Name=c.Name,Types=c.Types,Hours=c.Hours,Classroom=c.Classroom,Instructor=c.Instructor,Description=c.Description,Capacity=c.Capacity,Organizer=c.Organizer,Category=c.Category,Subcategory=c.Subcategory,Tag=c.Tag,PublishDate=c.PublishDate,RegistrationDeadline=c.RegistrationDeadline,StartsAt=c.StartsAt,EndsAt=c.EndsAt,VideoIds=ids};
    public void Apply(Course c){c.Code=Code.Trim().ToUpperInvariant();c.Name=Name.Trim();c.Types=Types;c.Hours=Hours;c.Classroom=Classroom.Trim();c.Instructor=Instructor.Trim();c.Description=Description.Trim();c.Capacity=Capacity;c.Organizer=Organizer.Trim();c.Category=Category.Trim();c.Subcategory=Subcategory.Trim();c.Tag=Tag.Trim();c.PublishDate=PublishDate;c.RegistrationDeadline=RegistrationDeadline;c.StartsAt=StartsAt;c.EndsAt=EndsAt;}
}
public sealed class VideoDraft { public string ExternalUrl {get;set;}=""; public int ExternalDurationSeconds {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string Description {get;set;}="";
    public string Source {get;set;}="";
    public decimal Hours {get;set;}
    public string Category {get;set;}="";
    public string Subcategory {get;set;}="";
    public string Tag {get;set;}="";
    public string PlaybackScope {get;set;}="AssignedCourses";
    public bool RequireWatch {get;set;}=true;
    public bool RequireExam {get;set;}
    public DateTime? PublicationDate {get;set;}
    public DateTime? AvailableFrom {get;set;}
    public DateTime? AvailableUntil {get;set;}
    public void Apply(VideoMaterial v){v.Code=Code.Trim().ToUpperInvariant();v.Name=Name.Trim();v.Description=Description.Trim();v.Source=Source.Trim();v.Hours=Hours;v.Category=Category.Trim();v.Subcategory=Subcategory.Trim();v.Tag=Tag.Trim();v.PlaybackScope=PlaybackScope;v.RequireWatch=RequireWatch;v.RequireExam=RequireExam;v.PublicationDate=PublicationDate;v.AvailableFrom=AvailableFrom;v.AvailableUntil=AvailableUntil;v.ExternalUrl=ExternalUrl;if(!string.IsNullOrEmpty(ExternalUrl))v.DurationSeconds=ExternalDurationSeconds;}
}
public static class CatalogEndpoints
{
    public static void MapCatalog(this RouteGroupBuilder group)
    {
        group.MapGet("/catalog/courses",async(TrainingDb db,HttpContext http)=>{
            var query=db.Courses.AsNoTracking().Where(c=>c.OwnerId!=null);
            if(!await PipelineEndpoints.IsSystemAdmin(http))query=query.Where(c=>c.OwnerId==AdminSecurity.MemberId(http.User));
            var courses=await query.OrderByDescending(c=>c.Id).ToListAsync();var ids=courses.Select(c=>c.Id).ToArray();
            var links=await db.CourseVideos.AsNoTracking().Where(x=>ids.Contains(x.CourseId)).OrderBy(x=>x.Order).ToListAsync();
            return Results.Ok(courses.Select(c=>CourseDraft.From(c,links.Where(x=>x.CourseId==c.Id).Select(x=>x.VideoId).ToArray())));
        });
        group.MapGet("/catalog/courses/{id:int}",async(int id,TrainingDb db,HttpContext http)=>{
            var c=await PipelineEndpoints.AccessibleCourse(id,db,http);if(c is null)return Results.NotFound();
            return Results.Ok(CourseDraft.From(c,await db.CourseVideos.Where(x=>x.CourseId==id).OrderBy(x=>x.Order).Select(x=>x.VideoId).ToArrayAsync()));
        });
        group.MapPost("/catalog/courses",(CourseDraft input,TrainingDb db,HttpContext http)=>SaveCourse(null,input,db,http));
        group.MapPost("/catalog/courses/{id:int}",(int id,CourseDraft input,TrainingDb db,HttpContext http)=>SaveCourse(id,input,db,http));
        group.MapGet("/videos",async(TrainingDb db,HttpContext http)=>{
            var query=db.VideoMaterials.AsNoTracking();
            if(!await PipelineEndpoints.IsSystemAdmin(http))query=query.Where(v=>v.OwnerId==AdminSecurity.MemberId(http.User));
            return Results.Ok(await query.OrderByDescending(v=>v.Id).Select(v=>new{v.Id,v.Code,v.Name,v.Description,v.Source,v.Hours,v.Category,v.Subcategory,v.Tag,v.PlaybackScope,v.RequireWatch,v.RequireExam,v.PublicationDate,v.AvailableFrom,v.AvailableUntil,v.DurationSeconds,v.ActiveMediaId,v.ExternalUrl,
                courseCount=db.CourseVideos.Count(x=>x.VideoId==v.Id),media=db.MediaJobs.Where(j=>j.Id==v.ActiveMediaId).Select(j=>new{j.Id,j.State,j.OriginalName,j.Size,j.Attempts,j.Error}).FirstOrDefault()}).ToListAsync());
        });
        group.MapPost("/videos",(VideoDraft input,TrainingDb db,HttpContext http)=>SaveVideo(null,input,db,http));
        group.MapPost("/videos/{id:int}",(int id,VideoDraft input,TrainingDb db,HttpContext http)=>SaveVideo(id,input,db,http));
        group.MapPost("/videos/{id:int}/media",(int id,HttpContext http,TrainingDb db,MediaStorage storage)=>PipelineEndpoints.UploadVideo(id,http,db,storage));
        group.MapPost("/videos/{id:int}/retry",async(int id,TrainingDb db,HttpContext http)=>{
            var v=await AccessibleVideo(id,db,http);if(v is null)return Results.NotFound();
            await using var tx=await db.Database.BeginTransactionAsync();
            var changed=await db.MediaJobs.Where(j=>j.Id==v.ActiveMediaId && j.State=="Failed").ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,"Queued").SetProperty(j=>j.Failures,0).SetProperty(j=>j.Error,(string?)null).SetProperty(j=>j.NextAttemptUtc,DateTime.UtcNow));
            if(changed==0)return Results.Conflict(new{error="只有轉碼失敗的教材可以重新排程。"});
            db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"video.retry",null,id.ToString(),"Failed","Queued","重新轉碼"));await db.SaveChangesAsync();await tx.CommitAsync();return Results.Accepted();
        });
        group.MapPost("/videos/{id:int}/playback",(int id,TrainingDb db,HttpContext http,IConfiguration config)=>Playback(null,id,db,http,config));
        group.MapPost("/catalog/courses/{courseId:int}/videos/{id:int}/playback",(int courseId,int id,TrainingDb db,HttpContext http,IConfiguration config)=>Playback(courseId,id,db,http,config));
        group.MapGet("/catalog/{kind}/{id:int}/files",async(string kind,int id,TrainingDb db,HttpContext http)=>{
            if(!await CanAccess(kind,id,db,http))return Results.NotFound();
            return Results.Ok(await db.CatalogFiles.Where(f=>kind=="courses"?f.CourseId==id:f.VideoId==id).Select(f=>new{f.Id,f.Kind,f.Name,f.Downloadable}).ToListAsync());
        });
        group.MapPost("/catalog/{kind}/{id:int}/files/{fileKind}",UploadFile);
        group.MapPost("/catalog/files/{id:guid}/settings",async(Guid id,FileSettings input,TrainingDb db,HttpContext http)=>{
            var f=await db.CatalogFiles.FirstOrDefaultAsync(f=>f.Id==id&&f.Kind=="material");
            if(f?.CourseId is null||await PipelineEndpoints.AccessibleCourse(f.CourseId.Value,db,http)==null)return Results.NotFound();
            var before=f.Downloadable;f.Downloadable=input.Downloadable;
            db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"catalog.file.settings",f.CourseId,f.Id.ToString(),before.ToString(),f.Downloadable.ToString(),"變更學員教材下載設定"));
            await db.SaveChangesAsync();return Results.Ok(new{f.Id,f.Downloadable});
        });
        group.MapGet("/catalog/files/{id:guid}",async(Guid id,TrainingDb db,HttpContext http)=>{
            var meta=await db.CatalogFiles.Where(f=>f.Id==id).Select(f=>new{f.CourseId,f.VideoId}).FirstOrDefaultAsync();
            if(meta is null||!await CanAccess(meta.CourseId!=null?"courses":"videos",meta.CourseId??meta.VideoId!.Value,db,http))return Results.NotFound();
            var f=await db.CatalogFiles.AsNoTracking().SingleAsync(f=>f.Id==id);
            http.Response.Headers.CacheControl="no-store";http.Response.Headers["X-Content-Type-Options"]="nosniff";
            return Results.File(f.Content,f.ContentType,f.Kind=="material"?f.Name:null);
        });
    }
    static bool Text(string? s,int max,bool required=false)=>s!=null&&s.Length<=max&&(!required||!string.IsNullOrWhiteSpace(s));
    static bool Code(string? s)=>s!=null&&Regex.IsMatch(s.Trim(),@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,39}\z");
    static bool Hours(decimal h)=>h>=0&&h<=9999&&decimal.Round(h,2)==h;
    static async Task<IResult> SaveCourse(int? id,CourseDraft input,TrainingDb db,HttpContext http)
    {
        var c=id is null?new Course{OwnerId=AdminSecurity.MemberId(http.User),Published=false}:await PipelineEndpoints.AccessibleCourse(id.Value,db,http);
        if(c is null)return Results.NotFound();
        if(id!=null&&(await db.CourseChapters.AnyAsync(x=>x.CourseId==c.Id)||await db.CourseRules.AnyAsync(x=>x.CourseId==c.Id)))return Results.Conflict(new{error="此課程已使用章節與版本管理，請使用新版課程管理頁。"});
        if(id is null && input.AutoCode){var classification=await CourseClassificationEndpoints.Resolve(db,input.CategoryCode,input.SubcategoryCode);if(classification==null)return Results.BadRequest(new{error="分類或次分類無效。"});input.Code=await CourseClassificationEndpoints.NextCode(db,classification.Value.Prefix);input.Category=classification.Value.Category;input.Subcategory=classification.Value.Subcategory;}
        if(!Code(input.Code)||!Text(input.Name,200,true)||!(input.Types is 1 or 2 or 4)||!Hours(input.Hours)||input.Capacity<0||input.Capacity>1000000||!Text(input.Classroom,200)||!Text(input.Instructor,200)||!Text(input.Description,5000)||!Text(input.Organizer,200)||!Text(input.Category,100)||!Text(input.Subcategory,100)||!Text(input.Tag,100)||input.VideoIds is null||input.VideoIds.Length>100||input.VideoIds.Distinct().Count()!=input.VideoIds.Length)
            return Results.BadRequest(new{error="請檢查編號（英數、-、_，最多40字）、名稱、課程型態、時數及欄位長度；教材不可重複。"});
        if(input.StartsAt>input.EndsAt||input.RegistrationDeadline>input.StartsAt||input.PublishDate>input.RegistrationDeadline)
            return Results.BadRequest(new{error="日期順序應為上架、報名截止、活動開始、活動結束。"});
        if(await CourseNames.Exists(db,input.Name,id))return Results.Conflict(new{error="課程名稱已存在，請使用不同的名稱。"});
        var code=input.Code.Trim().ToUpperInvariant();
        if(await db.Courses.AnyAsync(x=>!x.Archived&&x.Code==code&&x.Id!=c.Id))return Results.Conflict(new{error="課程編號已存在。"});
        var videos=db.VideoMaterials.Where(v=>input.VideoIds.Contains(v.Id));
        if(!await PipelineEndpoints.IsSystemAdmin(http))videos=videos.Where(v=>v.OwnerId==AdminSecurity.MemberId(http.User));
        if(await videos.CountAsync()!=input.VideoIds.Length)return Results.BadRequest(new{error="選用教材不存在或您無權使用。"});
        var before=JsonSerializer.Serialize(c);if(id!=null)db.Courses.Attach(c);input.Apply(c);
        await using var tx=await db.Database.BeginTransactionAsync();
        if(id is null)db.Courses.Add(c);
        try{await db.SaveChangesAsync();}catch(DbUpdateException e) when(IsUnique(e)){return Results.Conflict(new{error="課程編號已存在，請重新整理。"});}
        var oldLinks=await db.CourseVideos.Where(x=>x.CourseId==c.Id).ToListAsync();
        db.CourseVideos.RemoveRange(oldLinks.Where(x=>!input.VideoIds.Contains(x.VideoId)));
        foreach(var pair in input.VideoIds.Select((v,i)=>(v,i))){var link=oldLinks.FirstOrDefault(x=>x.VideoId==pair.v);if(link==null)db.CourseVideos.Add(new CourseVideo{CourseId=c.Id,VideoId=pair.v,Order=pair.i});else link.Order=pair.i;}
        // Revocation survives removing and subsequently re-adding the same material.
        await db.PlaybackGrants.Where(g=>g.CourseId==c.Id&&g.VideoId!=null&&!input.VideoIds.Contains(g.VideoId.Value)).ExecuteUpdateAsync(s=>s.SetProperty(g=>g.Revoked,true));
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,id is null?"course.created":"course.updated",c.Id,c.Id.ToString(),before,JsonSerializer.Serialize(input),"儲存課程及教材順序"));
        await db.SaveChangesAsync();await tx.CommitAsync();
        var result=CourseDraft.From(c,input.VideoIds);return id is null?Results.Created($"/api/pipeline/catalog/courses/{c.Id}",result):Results.Ok(result);
    }
    static async Task<IResult> SaveVideo(int? id,VideoDraft input,TrainingDb db,HttpContext http)
    {
        var v=id is null?new VideoMaterial{OwnerId=AdminSecurity.MemberId(http.User)!.Value}:await AccessibleVideo(id.Value,db,http);
        if(v is null)return Results.NotFound();
        if((input.ExternalUrl!=""&&(!Uri.TryCreate(input.ExternalUrl,UriKind.Absolute,out var external)||external.Scheme!="https"||input.ExternalUrl.Length>2000||input.ExternalDurationSeconds<1||input.ExternalDurationSeconds>36000))||!Code(input.Code)||!Text(input.Name,200,true)||!Text(input.Description,5000)||!Text(input.Source,500)||!Hours(input.Hours)||!Text(input.Category,100)||!Text(input.Subcategory,100)||!Text(input.Tag,100)||input.PlaybackScope is not ("AssignedCourses" or "PreviewOnly")||(!input.RequireWatch&&!input.RequireExam)||input.AvailableFrom>input.AvailableUntil)
            return Results.BadRequest(new{error="請檢查影片編號、名稱、時數、播放範圍、通過方式及上下架日期。"});

        var code=input.Code.Trim().ToUpperInvariant();if(await db.VideoMaterials.AnyAsync(x=>x.Code==code&&x.Id!=v.Id))return Results.Conflict(new{error="影片編號已存在。"});
        var name=input.Name.Trim().ToUpperInvariant();if(await db.VideoMaterials.AnyAsync(x=>x.Id!=v.Id&&x.Name.Trim().ToUpper()==name))return Results.Conflict(new{error="影片名稱已存在，請使用其他名稱。"});
        var before=JsonSerializer.Serialize(v);if(id!=null)db.VideoMaterials.Attach(v);input.Apply(v);
        await using var tx=await db.Database.BeginTransactionAsync();
        if(id is null)db.VideoMaterials.Add(v);
        try{await db.SaveChangesAsync();}catch(DbUpdateException e) when(IsUnique(e)){return Results.Conflict(new{error="影片編號已存在，請重新整理。"});}
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,id is null?"video.created":"video.updated",null,v.Id.ToString(),before,JsonSerializer.Serialize(v),"儲存影片教材"));await db.SaveChangesAsync();await tx.CommitAsync();
        return id is null?Results.Created($"/api/pipeline/videos/{v.Id}",new{v.Id}):Results.Ok(new{v.Id});
    }
    static bool IsUnique(DbUpdateException e)=>e.InnerException is Microsoft.Data.SqlClient.SqlException {Number:2601 or 2627}||e.InnerException is Microsoft.Data.Sqlite.SqliteException {SqliteErrorCode:19};
    public static async Task<VideoMaterial?> AccessibleVideo(int id,TrainingDb db,HttpContext http)
    {
        var v=await db.VideoMaterials.AsNoTracking().FirstOrDefaultAsync(v=>v.Id==id);
        return v is not null&&(v.OwnerId==AdminSecurity.MemberId(http.User)||await PipelineEndpoints.IsSystemAdmin(http))?v:null;
    }
    static async Task<bool> CanAccess(string kind,int id,TrainingDb db,HttpContext http)=>kind=="courses"?await PipelineEndpoints.AccessibleCourse(id,db,http)!=null:kind=="videos"&&await AccessibleVideo(id,db,http)!=null;
    public static async Task<IResult> Playback(int? courseId,int id,TrainingDb db,HttpContext http,IConfiguration config)
    {
        var v=await AccessibleVideo(id,db,http);if(v is null)return Results.NotFound();
        CourseVideo? relation=null;
        if(courseId!=null){
            if(await PipelineEndpoints.AccessibleCourse(courseId.Value,db,http)==null)return Results.NotFound();
            relation=await db.CourseVideos.AsNoTracking().FirstOrDefaultAsync(x=>x.CourseId==courseId&&x.VideoId==id);
            if(relation is null)return Results.NotFound();
        }
        if(!string.IsNullOrEmpty(v.ExternalUrl))return Results.Ok(new{url=v.ExternalUrl,external=true});
        var job=await db.MediaJobs.AsNoTracking().FirstOrDefaultAsync(j=>j.Id==v.ActiveMediaId&&j.State=="Ready");
        if(job?.OutputVersion is null)return Results.Conflict(new{error="影片尚未完成轉碼。"});
        var token=GrantTokens.New();var expires=DateTime.UtcNow.AddMinutes(15);
        db.PlaybackGrants.Add(new(){TokenHash=GrantTokens.Hash(token),RelationKey=relation?.AccessKey,CourseId=courseId,VideoId=id,MediaId=job.Id,OutputVersion=job.OutputVersion,UserId=AdminSecurity.MemberId(http.User)!.Value,SessionId=http.User.FindFirst("session_id")?.Value??"legacy",ExpiresUtc=expires});
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"video.authorized",courseId,id.ToString(),"","15-minute admin preview","管理員預覽（不計學習進度）"));await db.SaveChangesAsync();
        return Results.Ok(new{url=$"{(config["Media:PublicBaseUrl"]??"http://localhost:5082").TrimEnd('/')}/hls/{job.Id:D}/master.m3u8?token={token}",expiresUtc=expires});
    }
    static async Task<IResult> UploadFile(string kind,int id,string fileKind,HttpContext http,TrainingDb db)
    {
        if(!await CanAccess(kind,id,db,http))return Results.NotFound();
        if(fileKind!="cover"&&(fileKind!="material"||kind!="courses"))return Results.BadRequest();
        if(!http.Request.HasFormContentType)return Results.BadRequest();
        var form=await http.Request.ReadFormAsync(http.RequestAborted);var file=form.Files.GetFile("file");
        if(file is null||file.Length<8||file.Length>10*1024*1024||Path.GetFileName(file.FileName).Length>240)return Results.BadRequest(new{error="附件大小限 10 MiB，檔名最多240字。"});
        using var stream=new MemoryStream();await file.CopyToAsync(stream,http.RequestAborted);var data=stream.ToArray();var ext=Path.GetExtension(file.FileName).ToLowerInvariant();
        var png=ext==".png"&&data.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10});var jpg=(ext is ".jpg" or ".jpeg")&&data[0]==255&&data[1]==216&&data[2]==255;var pdf=ext==".pdf"&&System.Text.Encoding.ASCII.GetString(data,0,5)=="%PDF-";
        string? odf=null;
        if(ext is ".odt" or ".ods" or ".odp")try{using var zip=new System.IO.Compression.ZipArchive(new MemoryStream(data));var entry=zip.GetEntry("mimetype");if(entry!=null&&entry.Length<200){using var reader=new StreamReader(entry.Open());var type=reader.ReadToEnd();var expected=ext==".odt"?"application/vnd.oasis.opendocument.text":ext==".ods"?"application/vnd.oasis.opendocument.spreadsheet":"application/vnd.oasis.opendocument.presentation";if(type==expected)odf=type;}}catch(InvalidDataException){}
        if(fileKind=="cover"?!(png||jpg):!pdf&&odf==null)return Results.BadRequest(new{error="封面限 PNG/JPEG；教材限 PDF/ODF，且內容必須符合格式。"});
        await using var tx=await db.Database.BeginTransactionAsync();
        var old=await db.CatalogFiles.Where(f=>f.Kind==fileKind&&(kind=="courses"?f.CourseId==id:f.VideoId==id)).FirstOrDefaultAsync();
        var f=old??new CatalogFile{CourseId=kind=="courses"?id:null,VideoId=kind=="videos"?id:null,Kind=fileKind};
        f.Name=Path.GetFileName(file.FileName);f.Content=data;f.ContentType=png?"image/png":jpg?"image/jpeg":odf??"application/pdf";f.Downloadable=form["downloadable"]!="false";
        if(old is null)db.CatalogFiles.Add(f);
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"catalog.file.uploaded",f.CourseId,f.Id.ToString(),"",f.Name,"儲存封面或教材附件"));await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(new{f.Id,f.Name});
    }
}
public sealed record FileSettings(bool Downloadable);

