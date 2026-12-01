using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class LearningEndpoints {
 public sealed record PaperQuestion(int Id,string Prompt,string[] Options,int CorrectIndex,int Score,int Version);
 public sealed record SubmitInput(Guid PaperId,Dictionary<int,int> Answers);
 public sealed record PingInput(Guid Session,double Position,bool Playing);
 public static void MapLearning(this WebApplication app){
  var g=app.MapGroup("/api/learning/{id:int}").RequireAuthorization();
  g.AddEndpointFilter(async(ctx,next)=>{try{return await next(ctx);}catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="學習紀錄已更新，請重試。"});}});
  g.MapGet("/files",async(int id,TrainingDb db,HttpContext h)=>{var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();return Results.Ok(await db.CatalogFiles.Where(x=>x.CourseId==id&&x.Kind=="material"&&x.Downloadable).Select(x=>new{x.Id,x.Name}).ToListAsync());});
  g.MapGet("/files/{fileId:guid}",async(int id,Guid fileId,TrainingDb db,HttpContext h)=>{var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();var f=await db.CatalogFiles.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==fileId&&x.CourseId==id&&x.Kind=="material"&&x.Downloadable);if(f==null)return Results.NotFound();h.Response.Headers.CacheControl="no-store";h.Response.Headers["X-Content-Type-Options"]="nosniff";return Results.File(f.Content,f.ContentType,f.Name);});
  g.MapPost("/exam/start",StartExam);g.MapPost("/exam/submit",SubmitExam);
  g.MapGet("/videos",async(int id,TrainingDb db,HttpContext h)=>{var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();var links=await Links(db,id);var watched=await db.VideoWatches.Where(x=>x.EnrollmentId==e.Id).ToDictionaryAsync(x=>x.VideoId,x=>x.Seconds);return Results.Ok(links.Select(x=>new{x.VideoId,name=x.Video.Name,x.Video.DurationSeconds,chapter=x.ChapterId,watchedSeconds=watched.GetValueOrDefault(x.VideoId)}));});
  g.MapPost("/videos/{videoId:int}/start",StartVideo);
  g.MapPost("/videos/{videoId:int}/ping",PingVideo);
 }
 static int User(HttpContext h)=>AdminSecurity.MemberId(h.User)??0;
 static Task<Enrollment?> Enrollment(TrainingDb db,HttpContext h,int id)=>db.Enrollments.SingleOrDefaultAsync(x=>x.MemberId==User(h)&&x.CourseId==id);
 static async Task<List<CourseVideo>> Links(TrainingDb db,int id){var now=DateTime.UtcNow;var hasChapters=await db.CourseChapters.AnyAsync(x=>x.CourseId==id);var chapters=await db.CourseChapters.Where(x=>x.CourseId==id&&x.Enabled).Select(x=>x.Id).ToListAsync();return await db.CourseVideos.Include(x=>x.Video).Where(x=>x.CourseId==id&&x.Published&&((!hasChapters&&x.AllChapters)||(chapters.Count>0&&(x.AllChapters||chapters.Contains(x.ChapterId??0)||x.Chapters.Any(ch=>chapters.Contains(ch.ChapterId)))))&&(x.AvailableFrom==null||x.AvailableFrom<=now)&&(x.AvailableUntil==null||x.AvailableUntil.Value.AddDays(1)>now)&&(x.Video.AvailableFrom==null||x.Video.AvailableFrom<=now)&&(x.Video.AvailableUntil==null||x.Video.AvailableUntil.Value.AddDays(1)>now)&&x.Video.PlaybackScope=="AssignedCourses").OrderBy(x=>x.Order).ToListAsync();}

 public static async Task<bool> WatchedAllVideos(TrainingDb db,Course c,Enrollment e){
  var links=await Links(db,c.Id);
  if(links.Count==0)return !await db.CourseVideos.AnyAsync(x=>x.CourseId==c.Id)&&LearningRules.EffectiveSeconds(e)>=Math.Max(1,c.RequiredSeconds);
  var watched=await db.VideoWatches.Where(x=>x.EnrollmentId==e.Id).ToDictionaryAsync(x=>x.VideoId,x=>x.Seconds);
  return links.All(x=>x.Video.DurationSeconds>0&&watched.GetValueOrDefault(x.VideoId)>=Math.Max(1,x.Video.DurationSeconds-1));
 }
 public static async Task<IResult> StartExam(int id,TrainingDb db,HttpContext h){
  var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();
  if(!await WatchedAllVideos(db,c,e))return Results.BadRequest(new{error="請先完整觀看本課程所有影片，再參加測驗。"});
  await using var tx=await db.Database.BeginTransactionAsync();
  var r=await LearningRules.Rule(db,c,e);var now=DateTime.UtcNow;
  var paper=await db.ExamPapers.Where(x=>x.MemberId==e.MemberId&&x.CourseId==id&&x.SubmittedUtc==null&&x.ExpiresUtc>now).OrderByDescending(x=>x.StartedUtc).FirstOrDefaultAsync();
  if(paper==null){
   var count=await db.ExamPapers.CountAsync(x=>x.MemberId==e.MemberId&&x.CourseId==id);if(r.RetakeLimit>0&&count>=r.RetakeLimit)return Results.BadRequest(new{error="已達本課程作答次數上限（逾時亦計次）。"});
   var pool=await db.ExamQuestions.Where(x=>x.CourseId==id&&x.Enabled&&!x.Deleted).OrderBy(x=>x.Order).ToListAsync();if(pool.Count<c.DrawCount)return Results.BadRequest(new{error="啟用題目不足抽題數，請聯絡管理員。"});
   var picked=pool.OrderBy(_=>RandomNumberGenerator.GetInt32(int.MaxValue)).Take(c.DrawCount).ToArray();if(!c.ShuffleQuestions)picked=picked.OrderBy(x=>x.Order).ToArray();
   var questions=picked.Select(q=>{var options=JsonSerializer.Deserialize<string[]>(q.OptionsJson)!;var indices=Enumerable.Range(0,options.Length).ToArray();if(c.ShuffleOptions)indices=indices.OrderBy(_=>RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray();return new PaperQuestion(q.Id,q.Prompt,indices.Select(i=>options[i]).ToArray(),Array.IndexOf(indices,q.CorrectIndex),q.Score,q.Version);}).ToArray();
   paper=new ExamPaper{CourseId=id,MemberId=e.MemberId,ExpiresUtc=now.AddMinutes(c.ExamMinutes),QuestionsJson=JsonSerializer.Serialize(questions)};db.ExamPapers.Add(paper);e.Revision++;await db.SaveChangesAsync();
  }
  await tx.CommitAsync();var snapshot=JsonSerializer.Deserialize<PaperQuestion[]>(paper.QuestionsJson)!;
  return Results.Ok(new{paperId=paper.Id,paper.ExpiresUtc,questions=snapshot.Select(q=>new{q.Id,q.Prompt,q.Options,q.Score})});
 }
 public static async Task<IResult> SubmitExam(int id,SubmitInput input,TrainingDb db,HttpContext h){
  var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();
  if(!await WatchedAllVideos(db,c,e))return Results.BadRequest(new{error="請先完整觀看本課程所有影片，再參加測驗。"});
  var paper=await db.ExamPapers.SingleOrDefaultAsync(x=>x.Id==input.PaperId&&x.CourseId==id&&x.MemberId==e.MemberId);if(paper==null)return Results.NotFound();if(paper.SubmittedUtc!=null)return Results.Conflict(new{error="此試卷已交卷。"});if(DateTime.UtcNow>paper.ExpiresUtc)return Results.BadRequest(new{error="作答時間已結束，請重新開始測驗。"});
  var qs=JsonSerializer.Deserialize<PaperQuestion[]>(paper.QuestionsJson)!;if(input.Answers==null||input.Answers.Count!=qs.Length||qs.Any(q=>!input.Answers.TryGetValue(q.Id,out var a)||a<0||a>=q.Options.Length))return Results.BadRequest(new{error="請回答試卷的全部題目。"});
  await using var tx=await db.Database.BeginTransactionAsync();int score=(int)Math.Round(100m*qs.Where(q=>input.Answers[q.Id]==q.CorrectIndex).Sum(q=>q.Score)/qs.Sum(q=>q.Score),MidpointRounding.AwayFromZero);
  paper.Score=score;paper.SubmittedUtc=DateTime.UtcNow;paper.Revision++;e.BestScore=Math.Max(e.BestScore,score);e.Revision++;
  db.ExamAttempts.Add(new(){MemberId=e.MemberId,CourseId=id,Score=score,AnswersJson=JsonSerializer.Serialize(new{input.PaperId,input.Answers})});await db.SaveChangesAsync();var completed=await LearningRules.Complete(db,c,e);await db.SaveChangesAsync();await tx.CommitAsync();var r=await LearningRules.Rule(db,c,e);return Results.Ok(new{score,bestScore=e.BestScore,passed=score>=r.ScoreMin,completed});
 }
 static async Task<IResult> StartVideo(int id,int videoId,TrainingDb db,HttpContext h,IConfiguration config){
  var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();var links=await Links(db,id);var l=links.FirstOrDefault(x=>x.VideoId==videoId);if(l==null)return Results.NotFound();var rule=await LearningRules.Rule(db,c,e);
  if(rule.Sequential){var earlier=links.TakeWhile(x=>x.VideoId!=videoId);foreach(var prev in earlier){var seconds=await db.VideoWatches.Where(x=>x.EnrollmentId==e.Id&&x.VideoId==prev.VideoId).Select(x=>x.Seconds).FirstOrDefaultAsync();if(seconds<Math.Max(0,prev.Video.DurationSeconds-1))return Results.BadRequest(new{error="請先完成前面的章節影片。"});}}
  var job=await db.MediaJobs.SingleOrDefaultAsync(x=>x.Id==l.Video.ActiveMediaId&&x.State=="Ready");if(string.IsNullOrEmpty(l.Video.ExternalUrl)&&job?.OutputVersion==null)return Results.BadRequest(new{error="影片尚未完成轉碼。"});
  await using var tx=await db.Database.BeginTransactionAsync();var w=await db.VideoWatches.SingleOrDefaultAsync(x=>x.EnrollmentId==e.Id&&x.VideoId==videoId)??new VideoWatch{EnrollmentId=e.Id,VideoId=videoId};if(w.Id==0)db.VideoWatches.Add(w);
  foreach(var other in await db.VideoWatches.Where(x=>x.EnrollmentId==e.Id).ToListAsync()){other.SessionId=Guid.Empty;other.HasBaseline=false;other.Revision++;}
  w.SessionId=Guid.NewGuid();w.LastPingUtc=DateTime.UtcNow;w.HasBaseline=false;w.CreditRemainder=0;w.Revision++;e.Revision++;
  var token=GrantTokens.New();if(string.IsNullOrEmpty(l.Video.ExternalUrl))db.PlaybackGrants.Add(new(){TokenHash=GrantTokens.Hash(token),CourseId=id,VideoId=videoId,RelationKey=l.AccessKey,UserId=e.MemberId,MediaId=job!.Id,OutputVersion=job.OutputVersion!,SessionId="learner:"+e.MemberId,ExpiresUtc=DateTime.UtcNow.AddHours(4),IsLearner=true});await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(new{session=w.SessionId,url=!string.IsNullOrEmpty(l.Video.ExternalUrl)?l.Video.ExternalUrl:$"{config["Media:PublicBaseUrl"]}/hls/{job!.Id}/master.m3u8?token={token}",subtitle=l.Subtitle,l.Video.DurationSeconds,requiredSeconds=rule.WatchSeconds});
 }
 static async Task<IResult> PingVideo(int id,int videoId,PingInput input,TrainingDb db,HttpContext h){
  var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();
  var l=(await Links(db,id)).FirstOrDefault(x=>x.VideoId==videoId);if(l==null)return Results.NotFound();var w=await db.VideoWatches.SingleOrDefaultAsync(x=>x.EnrollmentId==e.Id&&x.VideoId==videoId&&x.SessionId==input.Session);if(w==null||input.Session==Guid.Empty)return Results.BadRequest(new{error="播放工作階段已更換，請重新開啟影片。"});
  if(!double.IsFinite(input.Position)||input.Position<0||input.Position>l.Video.DurationSeconds+2)return Results.BadRequest(new{error="播放位置無效。"});var now=DateTime.UtcNow;var elapsed=(now-w.LastPingUtc).TotalSeconds;
  if(w.HasBaseline&&input.Playing&&elapsed>=0.3&&elapsed<=30&&input.Position>w.LastPosition&&input.Position-w.LastPosition<=elapsed*1.35+1.5){var ranges=JsonSerializer.Deserialize<List<int[]>>(w.RangesJson)!;var budget=elapsed+w.CreditRemainder;var limit=(int)Math.Floor(budget);w.CreditRemainder=budget-limit;var begin=Math.Max(0,(int)w.LastPosition);ranges.Add(new[]{begin,Math.Min(Math.Min(l.Video.DurationSeconds,(int)input.Position),begin+limit)});var merged=new List<int[]>();foreach(var a in ranges.Where(a=>a[1]>a[0]).OrderBy(a=>a[0])){if(merged.Count==0||a[0]>merged[^1][1])merged.Add(a);else merged[^1][1]=Math.Max(merged[^1][1],a[1]);}var seconds=merged.Sum(a=>a[1]-a[0]);e.WatchedSeconds+=Math.Max(0,seconds-w.Seconds);w.Seconds=seconds;w.RangesJson=JsonSerializer.Serialize(merged);}
  if(!input.Playing||elapsed>30||input.Position-w.LastPosition>elapsed*1.35+1.5)w.CreditRemainder=0;w.LastPosition=input.Position;w.LastPingUtc=now;w.HasBaseline=true;w.Revision++;e.Revision++;await LearningRules.Complete(db,c,e);await db.SaveChangesAsync();h.RequestServices.GetRequiredService<OnlinePresence>().Playback(e.MemberId,input.Session,input.Playing,now);var rule=await LearningRules.Rule(db,c,e);return Results.Ok(new{watchedSeconds=LearningRules.EffectiveSeconds(e),requiredSeconds=rule.WatchSeconds,completed=e.PassedUtc!=null});
 }
}
