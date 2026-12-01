using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class TrialEndpoints {
 public static void MapCourseTrials(this WebApplication app){
  app.MapPost("/api/courses/{id:int}/trial",async(int id,TrainingDb db,IConfiguration config)=>{
   var now=DateTime.UtcNow;var course=await db.Courses.FindAsync(id);
   if(course==null||!LearningRules.Available(course,now))return Results.NotFound();
   var hasChapters=await db.CourseChapters.AnyAsync(c=>c.CourseId==id);
   var chapters=await db.CourseChapters.Where(c=>c.CourseId==id&&c.Enabled).Select(c=>c.Id).ToListAsync();
   var links=await db.CourseVideos.Include(x=>x.Video).Include(x=>x.Chapters).Where(x=>x.CourseId==id&&x.Published).OrderBy(x=>x.Order).ToListAsync();
   var link=links.FirstOrDefault(x=>x.Video.PlaybackScope=="AssignedCourses"&&(x.AvailableFrom==null||x.AvailableFrom<=now)&&(x.AvailableUntil==null||x.AvailableUntil.Value.Date.AddDays(1)>now)&&(x.Video.AvailableFrom==null||x.Video.AvailableFrom<=now)&&(x.Video.AvailableUntil==null||x.Video.AvailableUntil.Value.Date.AddDays(1)>now)&&((!hasChapters&&x.AllChapters)||(chapters.Count>0&&(x.AllChapters||(x.ChapterId.HasValue&&chapters.Contains(x.ChapterId.Value))||x.Chapters.Any(c=>chapters.Contains(c.ChapterId))))));
   if(link==null)return Results.NotFound(new{error="此課程目前沒有可試播影片。"});
   var job=await db.MediaJobs.FirstOrDefaultAsync(j=>j.Id==link.Video.ActiveMediaId&&j.State=="Ready");
   if(job==null||string.IsNullOrEmpty(job.OutputVersion))return Results.BadRequest(new{error="影片尚未準備完成，請稍後試播。"});
   var token=GrantTokens.New();
   db.PlaybackGrants.Add(new(){TokenHash=GrantTokens.Hash(token),CourseId=id,VideoId=link.VideoId,RelationKey=link.AccessKey,MediaId=job.Id,OutputVersion=job.OutputVersion,UserId=0,SessionId="course-trial",ExpiresUtc=now.AddMinutes(10)});
   await db.SaveChangesAsync();
   return Results.Ok(new{url=$"{config["Media:PublicBaseUrl"]}/hls/{job.Id}/master.m3u8?token={token}",limitSeconds=60});
  });
 }
}
