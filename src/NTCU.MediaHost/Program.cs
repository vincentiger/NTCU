using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
var builder=WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory,"appsettings.json"),optional:true).AddEnvironmentVariables().AddCommandLine(args);
builder.Logging.AddFilter("Microsoft.AspNetCore",LogLevel.Warning); // Never log bearer URLs.
builder.Services.AddDbContext<TrainingDb>(o=>PipelineDatabase.Configure(o,builder.Configuration));
builder.Services.AddSingleton<MediaStorage>();
builder.Services.AddSingleton<MediaCapacityMonitor>();
builder.Services.AddHostedService(sp=>sp.GetRequiredService<MediaCapacityMonitor>());
builder.Services.AddCors(o=>o.AddDefaultPolicy(p=>p.WithOrigins(builder.Configuration["Media:WebOrigin"]??"http://localhost:5081").WithMethods("GET","HEAD").AllowAnyHeader().WithExposedHeaders("Content-Length","Content-Range","Accept-Ranges")));
var app=builder.Build();app.UseCors();
app.MapGet("/health/capacity",(MediaCapacityMonitor monitor,HttpContext h)=>{h.Response.Headers.CacheControl="no-store";return Results.Ok(new{status=monitor.Status});});
app.MapGet("/health",()=>Results.Ok(new{service="media"}));
app.MapMethods("/hls/{id:guid}/{file}",["GET","HEAD"],async(Guid id,string file,string? token,TrainingDb db,MediaStorage storage,HttpContext http)=>{
    http.Response.Headers.CacheControl="no-store";http.Response.Headers["Referrer-Policy"]="no-referrer";
    if(!GrantTokens.ValidFormat(token))return Results.Unauthorized();
    if(!Regex.IsMatch(file,@"\A(master\.m3u8|original\.m3u8|original_\d{5,}\.ts|(360|720)p\.m3u8|(360|720)p_\d{5,}\.ts)\z"))return Results.NotFound();
    var hash=GrantTokens.Hash(token!);var now=DateTime.UtcNow;
    var grant=await db.PlaybackGrants.AsNoTracking().FirstOrDefaultAsync(g=>g.TokenHash==hash && g.MediaId==id && !g.Revoked && g.ExpiresUtc>now);
    if(grant is null)return Results.Unauthorized();
    if(await db.PipelineAudits.AnyAsync(a=>a.Action=="auth.logout" && a.Target==grant.SessionId))return Results.Unauthorized();
    var trial=grant.SessionId=="course-trial";
    if(trial){var course=await db.Courses.FindAsync(grant.CourseId);if(course==null||!LearningRules.Available(course,now))return Results.Unauthorized();var relation=await db.CourseVideos.Include(x=>x.Video).FirstOrDefaultAsync(x=>x.CourseId==grant.CourseId&&x.VideoId==grant.VideoId);if(relation==null||!relation.Published||relation.Video.PlaybackScope!="AssignedCourses"||relation.AvailableFrom>now||relation.AvailableUntil?.Date.AddDays(1)<=now||relation.Video.AvailableFrom>now||relation.Video.AvailableUntil?.Date.AddDays(1)<=now)return Results.Unauthorized();if(!((relation.AllChapters&&!await db.CourseChapters.AnyAsync(x=>x.CourseId==relation.CourseId))||await db.CourseChapters.AnyAsync(x=>x.CourseId==relation.CourseId&&x.Enabled&&(relation.AllChapters||x.Id==relation.ChapterId||db.Set<CourseVideoChapter>().Any(a=>a.CourseId==relation.CourseId&&a.VideoId==relation.VideoId&&a.ChapterId==x.Id)))))return Results.Unauthorized();}
    else if(grant.IsLearner){
        var c=await db.Courses.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==grant.CourseId);if(c==null||!LearningRules.Available(c,now)||!await db.Members.AnyAsync(x=>x.Id==grant.UserId&&x.EmailVerified)||!await db.Enrollments.AnyAsync(x=>x.MemberId==grant.UserId&&x.CourseId==c.Id))return Results.Unauthorized();
        var link=await db.CourseVideos.AsNoTracking().Include(x=>x.Video).FirstOrDefaultAsync(x=>x.CourseId==c.Id&&x.VideoId==grant.VideoId);
        if(link==null||!link.Published||link.Video.PlaybackScope!="AssignedCourses"||link.AvailableFrom>now||link.AvailableUntil?.Date.AddDays(1)<=now||link.Video.AvailableFrom>now||link.Video.AvailableUntil?.Date.AddDays(1)<=now||!((link.AllChapters&&!await db.CourseChapters.AnyAsync(x=>x.CourseId==link.CourseId))||await db.CourseChapters.AnyAsync(x=>x.CourseId==link.CourseId&&x.Enabled&&(link.AllChapters||x.Id==link.ChapterId||db.Set<CourseVideoChapter>().Any(a=>a.CourseId==link.CourseId&&a.VideoId==link.VideoId&&a.ChapterId==x.Id)))))return Results.Unauthorized();
    }else if(!await AdminAccountEligibility.Members(db).AnyAsync(m=>m.Id==grant.UserId))return Results.Unauthorized();
    var current=await db.MediaJobs.AsNoTracking().AnyAsync(m=>m.Id==id && m.State=="Ready" && m.OutputVersion==grant.OutputVersion && ((m.VideoId!=null && m.Video!.ActiveMediaId==id)||(m.VideoId==null && m.Course!=null && m.Course.ActiveMediaId==id)));
    if(!current)return Results.Unauthorized();
    if(grant.VideoId!=null && !await db.VideoMaterials.AnyAsync(v=>v.Id==grant.VideoId&&v.ActiveMediaId==id))return Results.Unauthorized();
    if(grant.CourseId!=null && grant.VideoId!=null && !await db.CourseVideos.AnyAsync(x=>x.CourseId==grant.CourseId&&x.VideoId==grant.VideoId&&x.AccessKey==grant.RelationKey))return Results.Unauthorized();
    var path=Path.Combine(storage.Output(id,grant.OutputVersion),file);
    if(!File.Exists(path))return Results.NotFound();
    if(file.EndsWith(".m3u8")){
        var lines=await File.ReadAllLinesAsync(path);
        if(trial&&file!="master.m3u8")lines=TrialPlaylist.Limit(lines);
        var rewritten=lines.Select(l=>string.IsNullOrWhiteSpace(l)||l.StartsWith('#')?l:$"{l}?token={token}");
        return Results.Text(string.Join('\n',rewritten)+"\n","application/vnd.apple.mpegurl");
    }
    if(trial){var playlist=file.StartsWith("original_")?"original.m3u8":file.StartsWith("360p_")?"360p.m3u8":"720p.m3u8";var manifest=Path.Combine(storage.Output(id,grant.OutputVersion),playlist);if(!File.Exists(manifest)||!TrialPlaylist.Allows(TrialPlaylist.Limit(await File.ReadAllLinesAsync(manifest)),file))return Results.StatusCode(403);}
    return Results.File(path,"video/mp2t",enableRangeProcessing:true);
});
app.Run();
public partial class MediaProgram {}
