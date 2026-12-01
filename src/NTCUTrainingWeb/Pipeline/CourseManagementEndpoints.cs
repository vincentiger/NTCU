using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class CourseManagementEndpoints {
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
 static Course Current(HttpContext h)=>(Course)h.Items["managed-course"]!;
 static void Check(HttpContext h,int revision){if(Current(h).Revision!=revision)throw new StaleEdit();}
 static void Require(bool condition,string error){if(!condition)throw new ArgumentException(error);}
 static void Note(HttpContext h,string action,object? before,object? after,string reason="")=>h.Items["change"]=new[]{action,JsonSerializer.Serialize(before,Json),JsonSerializer.Serialize(after,Json),reason};
 public static void MapCourseManagement(this RouteGroupBuilder parent){
  // 線上測驗總覽：每門課程的題庫、抽題、通過條件與作答統計（依課程擁有者範圍）。
  parent.MapGet("/exam-overview",async(TrainingDb db,HttpContext h)=>{
   var denied=await AdminSecurity.Check(h,"questions.read");if(denied!=null)return denied;
   var query=db.Courses.AsNoTracking().Where(c=>c.OwnerId!=null&&!c.Archived);
   if(!await PipelineEndpoints.IsSystemAdmin(h))query=query.Where(c=>c.OwnerId==AdminSecurity.MemberId(h.User));
   var courses=await query.OrderBy(c=>c.Code).ToListAsync();var ids=courses.Select(c=>c.Id).ToArray();
   var bank=await db.ExamQuestions.AsNoTracking().Where(q=>ids.Contains(q.CourseId)&&!q.Deleted).GroupBy(q=>q.CourseId)
    .Select(g=>new{CourseId=g.Key,Total=g.Count(),Enabled=g.Count(q=>q.Enabled)}).ToDictionaryAsync(x=>x.CourseId);
   var rules=(await db.CourseRules.AsNoTracking().Where(r=>ids.Contains(r.CourseId)).ToListAsync())
    .GroupBy(r=>r.CourseId).ToDictionary(g=>g.Key,g=>g.OrderByDescending(r=>r.Version).First());
   var attempts=await db.ExamAttempts.AsNoTracking().Where(a=>ids.Contains(a.CourseId)).Select(a=>new{a.CourseId,a.MemberId,a.Score,a.SubmittedUtc}).ToListAsync();
   return Results.Ok(courses.Select(c=>{
    var rule=rules.GetValueOrDefault(c.Id)??LearningRules.Legacy(c);var b=bank.GetValueOrDefault(c.Id);
    var list=attempts.Where(a=>a.CourseId==c.Id).ToList();
    return new{c.Id,c.Code,c.Name,c.Published,c.Revision,c.DrawCount,c.ExamMinutes,c.ShuffleQuestions,c.ShuffleOptions,
     total=b?.Total??0,enabled=b?.Enabled??0,
     rule=new{rule.ScoreMin,rule.RetakeLimit,rule.PassMode,rule.ScorePolicy,rule.Version},
     attempts=list.Count,examinees=list.Select(a=>a.MemberId).Distinct().Count(),
     average=list.Count==0?(double?)null:Math.Round(list.Average(a=>a.Score),1),
     passRate=list.Count==0?(double?)null:Math.Round(100.0*list.Count(a=>a.Score>=rule.ScoreMin)/list.Count,1),
     lastUtc=list.Count==0?(DateTime?)null:list.Max(a=>a.SubmittedUtc)};
   }));
  });
  var g=parent.MapGroup("/management/courses/{id:int}");
  g.AddEndpointFilter(async(ctx,next)=>{
   var h=ctx.HttpContext;var db=h.RequestServices.GetRequiredService<TrainingDb>();int id=int.Parse((string)h.Request.RouteValues["id"]!);
   var access=await PipelineEndpoints.AccessibleCourse(id,db,h);if(access==null)return Results.NotFound();
   var route=h.Request.Path.Value!;string? permission=route.Contains("progress")||route.EndsWith("/adjust-watch")?"learning.read":route.Contains("question")||route.EndsWith("/audit-log")||route.EndsWith("/import")||route.EndsWith("/exam-settings")?(HttpMethods.IsPost(h.Request.Method)?"questions.write":"questions.read"):null;
   if(permission!=null){var denied=await AdminSecurity.Check(h,permission);if(denied!=null)return denied;}
   var c=await db.Courses.SingleAsync(x=>x.Id==id);h.Items["managed-course"]=c;
   var post=HttpMethods.IsPost(h.Request.Method);if(!post)return await next(ctx);
   await using var tx=await db.Database.BeginTransactionAsync();
   try{var result=await next(ctx);if(result is IStatusCodeHttpResult status&&status.StatusCode>=400)return result;
    c.Revision++;c.UpdatedUtc=DateTime.UtcNow;
    var change=h.Items["change"] as string[]??new[]{"course.management","","",""};
    db.PipelineAudits.Add(PipelineEndpoints.Audit(h,change[0],id,id.ToString(),change[1],change[2],change[3]));
    await db.SaveChangesAsync();await tx.CommitAsync();if(h.Items.ContainsKey("cleanup-media")){try{await MediaCleanup.Sweep(db,h.RequestServices.GetRequiredService<MediaStorage>());}catch(Exception ex){h.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("MediaCleanup").LogWarning(ex,"Media deletion queued for background retry");}}return result;
   }catch(StaleEdit){return Results.Conflict(new{error="此課程已被更新，請重新載入後再儲存。"});}
    catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="資料已被另一個操作更新，請重新載入。"});}
    catch(ArgumentException e){return Results.BadRequest(new{error=e.Message});}
  });
  g.MapGet("",Workspace);
  g.MapPost("/video-assignment",async(VideoAssignment v,TrainingDb db,HttpContext h)=>{
   Check(h,v.Revision);var c=Current(h);Require(v.ChapterIds!=null&&v.ChapterIds.Length<=100,"章節選擇無效。");
   var chapters=await db.CourseChapters.Where(x=>x.CourseId==c.Id).ToListAsync();var ids=v.ChapterIds!.Distinct().ToArray();
   Require(v.AllChapters||ids.Length>0,"請選擇共用或至少一個章節。");Require(ids.All(id=>chapters.Any(ch=>ch.Id==id)),"章節不屬於本課程。");
   Require(await CatalogEndpoints.AccessibleVideo(v.VideoId,db,h)!=null,"影片不存在或無權使用。");
   var link=await db.CourseVideos.Include(x=>x.Chapters).SingleOrDefaultAsync(x=>x.CourseId==c.Id&&x.VideoId==v.VideoId);
   if(link==null){Require(await db.CourseVideos.CountAsync(x=>x.CourseId==c.Id)<100,"每門課程最多 100 支影片。");link=new CourseVideo{CourseId=c.Id,VideoId=v.VideoId,Order=await db.CourseVideos.CountAsync(x=>x.CourseId==c.Id)};db.CourseVideos.Add(link);}
   db.RemoveRange(link.Chapters);link.Chapters.Clear();await db.SaveChangesAsync();link.AllChapters=v.AllChapters;link.ChapterId=null;
   if(!v.AllChapters)foreach(var ch in ids)link.Chapters.Add(new(){CourseId=c.Id,VideoId=v.VideoId,ChapterId=ch});
   await db.PlaybackGrants.Where(x=>x.CourseId==c.Id).ExecuteUpdateAsync(x=>x.SetProperty(g=>g.Revoked,true));
   Note(h,"course.video.assignment","",v,"設定影片適用章節");return Results.Ok();
  });
  g.MapPost("/delete",async(RevisionInput v,TrainingDb db,HttpContext h)=>{
   Check(h,v.Revision);var c=Current(h);Require(!c.Archived,"此課程已刪除或停用，請重新整理。");
   var links=await db.CourseVideos.Where(x=>x.CourseId==c.Id).ToListAsync();var videoIds=links.Select(x=>x.VideoId).ToArray();
   var canDeleteAny=await PipelineEndpoints.IsSystemAdmin(h);var actor=AdminSecurity.MemberId(h.User);
   var removable=await db.VideoMaterials.Where(v=>(canDeleteAny||v.OwnerId==actor)&&videoIds.Contains(v.Id)&&!db.CourseVideos.Any(x=>x.VideoId==v.Id&&x.CourseId!=c.Id)&&!db.Courses.Any(other=>other.Id!=c.Id&&other.ActiveMediaId!=null&&db.MediaJobs.Any(j=>j.VideoId==v.Id&&j.Id==other.ActiveMediaId))).ToListAsync();
   var removedIds=removable.Select(x=>x.Id).ToArray();
   var deletedChapters=await db.CourseChapters.Where(x=>x.CourseId==c.Id).ToListAsync();
   Note(h,"course.deleted",new{c.Archived,c.Published,chapters=deletedChapters.Select(ch=>new{ch.Id,ch.Title,ch.Description,ch.Order,ch.Enabled}),videos=removable.Select(v=>new{v.Id,v.Code,v.Name})},new{Archived=true,Published=false,removedVideos=removedIds,retainedSharedVideos=videoIds.Except(removedIds)},"刪除課程及非共用影片；實體檔案排入清理，保留學習與稽核紀錄");
   db.CourseVideos.RemoveRange(links);
   await db.SaveChangesAsync(); // Delete video/chapter associations before restricted chapter foreign keys.
   db.CourseChapters.RemoveRange(deletedChapters);
   await db.PlaybackGrants.Where(x=>x.VideoId!=null&&removedIds.Contains(x.VideoId.Value)).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));
   await db.MediaJobs.Where(j=>(j.VideoId!=null&&removedIds.Contains(j.VideoId.Value))||(j.CourseId==c.Id&&j.VideoId==null&&!db.Courses.Any(other=>other.Id!=c.Id&&other.ActiveMediaId==j.Id))).ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,"DeletePending").SetProperty(j=>j.VideoId,(int?)null).SetProperty(j=>j.UpdatedUtc,DateTime.UtcNow));
   db.CatalogFiles.RemoveRange(await db.CatalogFiles.Where(f=>f.VideoId!=null&&removedIds.Contains(f.VideoId.Value)).ToListAsync());
   db.VideoMaterials.RemoveRange(removable);c.ActiveMediaId=null;h.Items["cleanup-media"]=true;
   c.Archived=true;c.Published=false;
   await db.PlaybackGrants.Where(x=>x.CourseId==c.Id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));
   return Results.Ok();
  });
  g.MapPost("/basic",async(BasicInput v,TrainingDb db,HttpContext h)=>{
   Check(h,v.Revision);var c=Current(h);Require(!c.Archived,"課程已停用，請先恢復。");
   Require(!string.IsNullOrWhiteSpace(v.Name)&&v.Name.Length<=200&&System.Text.RegularExpressions.Regex.IsMatch(v.Code??"",@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,39}\z"),"課程名稱及編號格式不正確。");
   Require((v.Types is 1 or 2 or 4)&&v.Hours>0&&v.Hours<=9999&&v.Capacity>=0&&v.Capacity<=1000000,"課程型態、時數或人數無效。");
   Require(v.Description?.Length<=5000&&v.VideoDescription?.Length<=5000&&v.Instructor?.Length<=200&&v.Classroom?.Length<=200&&v.Organizer?.Length<=200&&v.Category?.Length<=100&&v.Subcategory?.Length<=100&&v.Tag?.Length<=100,"欄位過長或空值。");
   Require(!(v.PublishDate>v.UnpublishDate||v.StartsAt>v.EndsAt||v.RegistrationDeadline>v.StartsAt),"日期順序不正確。");
   if(await CourseNames.Exists(db,v.Name,c.Id))return Results.Conflict(new{error="課程名稱已存在，請使用不同的名稱。"});
   var code=v.Code!.ToUpperInvariant();Require(!await db.Courses.AnyAsync(x=>!x.Archived&&x.Code==code&&x.Id!=c.Id),"課程編號已存在。");
   Note(h,"course.basic",new{c.Name,c.Code,c.Description},v);
   c.Code=code;c.Name=v.Name.Trim();c.Types=v.Types;c.Hours=v.Hours;c.Instructor=v.Instructor!;c.Classroom=v.Classroom!;c.Organizer=v.Organizer!;c.Capacity=v.Capacity;c.Category=v.Category!;c.Subcategory=v.Subcategory!;c.Tag=v.Tag!;c.Description=v.Description!;c.VideoDescription=v.VideoDescription!;c.PublishDate=v.PublishDate;c.UnpublishDate=v.UnpublishDate;c.RegistrationDeadline=v.RegistrationDeadline;c.StartsAt=v.StartsAt;c.EndsAt=v.EndsAt;
      if(v.WatchMinutes.HasValue||v.StandardScore.HasValue){
    var rule=await db.CourseRules.Where(x=>x.CourseId==c.Id).OrderByDescending(x=>x.Version).FirstOrDefaultAsync()??LearningRules.Legacy(c);
    var minutes=v.WatchMinutes??(rule.WatchSeconds/60);var score=v.StandardScore??rule.ScoreMin;
    if(minutes*60!=rule.WatchSeconds||score!=rule.ScoreMin){
     await SaveRules(new RuleInput{Revision=v.Revision,WatchMinutes=minutes,ScoreMin=score,ScorePolicy=rule.ScorePolicy,RetakeLimit=rule.RetakeLimit,PassMode=rule.PassMode,Sequential=rule.Sequential,RequireSurvey=rule.RequireSurvey,Scope="new_only",Reason="基本資料更新觀看時數標準及標準分數（僅新學員）"},db,h);
     Note(h,"course.basic",new{c.Id},v,"含通過標準，僅新學員套用");
    }
   }
   await CourseDirectoryEndpoints.SetOrganizations(db,c,v.OrganizationIds);return Results.Ok(new{saved=true});
  });
  g.MapPost("/chapters",SaveChapters);
  g.MapPost("/rules",SaveRules);
  g.MapPost("/questions",async(ManagedQuestionInput v,TrainingDb db,HttpContext h)=>{Check(h,v.Revision);ValidateQuestion(v);var c=Current(h);ExamQuestion? q=v.Id==0?new(){CourseId=c.Id,Order=(await db.ExamQuestions.Where(x=>x.CourseId==c.Id).MaxAsync(x=>(int?)x.Order)??0)+1}:await db.ExamQuestions.SingleOrDefaultAsync(x=>x.Id==v.Id&&x.CourseId==c.Id&&!x.Deleted);Require(q!=null,"題目不存在。");var before=JsonSerializer.Serialize(q);Apply(q!,v);if(v.Id==0)db.ExamQuestions.Add(q!);else q!.Version++;Note(h,"course.question",before,v);return Results.Ok(new{saved=true});});
  g.MapPost("/question-delete",async(QuestionDelete v,TrainingDb db,HttpContext h)=>{Check(h,v.Revision);var q=await db.ExamQuestions.SingleOrDefaultAsync(x=>x.Id==v.QuestionId&&x.CourseId==Current(h).Id&&!x.Deleted);Require(q!=null,"題目不存在。");q!.Deleted=true;q.Enabled=false;q.Version++;Note(h,"course.question.deleted",q.Id,null,"停用並保留歷史試卷");return Results.Ok();});
  g.MapPost("/exam-settings",(ExamSettings v,HttpContext h)=>{Check(h,v.Revision);Require(v.DrawCount is >=1 and <=50&&v.DurationMinutes is >=5 and <=180,"抽題數須 1–50；作答時間須 5–180 分鐘。");var c=Current(h);Note(h,"course.exam-settings",new{c.DrawCount,c.ExamMinutes},v);c.DrawCount=v.DrawCount;c.ExamMinutes=v.DurationMinutes;c.ShuffleOptions=v.ShuffleOptions;c.ShuffleQuestions=v.ShuffleQuestions;return Results.Ok();});
  g.MapPost("/import",Import);
  g.MapGet("/questions.csv",async(TrainingDb db,HttpContext h)=>{var c=Current(h);var qs=await db.ExamQuestions.Where(x=>x.CourseId==c.Id&&!x.Deleted).OrderBy(x=>x.Order).ToListAsync();var rows=new List<IEnumerable<object?>>{new[]{"type","prompt","A","B","C","D","answer","score","explanation"}};foreach(var q in qs){var op=JsonSerializer.Deserialize<string[]>(q.OptionsJson)!;rows.Add(new object?[]{q.Type,q.Prompt,op.ElementAtOrDefault(0),op.ElementAtOrDefault(1),op.ElementAtOrDefault(2),op.ElementAtOrDefault(3),((char)('A'+q.CorrectIndex)).ToString(),q.Score,q.Explanation});}db.PipelineAudits.Add(PipelineEndpoints.Audit(h,"course.questions.export",c.Id,c.Id.ToString(),"",qs.Count.ToString(),"匯出題庫"));await db.SaveChangesAsync();return Results.File(Encoding.UTF8.GetBytes(CourseCsv.Write(rows)),"text/csv; charset=utf-8","questions.csv");});
  g.MapPost("/publish",async(PublishInput v,TrainingDb db,HttpContext h)=>{
   Check(h,v.Revision);var c=Current(h);if(v.Published){Require(!c.Archived&&c.Hours>0,"請先填寫時數並恢復課程。");var chapters=await db.CourseChapters.Where(x=>x.CourseId==c.Id&&x.Enabled).Select(x=>x.Id).ToListAsync();Require(chapters.Count>0,"上架前至少需要一個啟用章節。");var links=await db.CourseVideos.Where(x=>x.CourseId==c.Id&&x.Published&&(x.AllChapters||chapters.Contains(x.ChapterId??0)||x.Chapters.Any(ch=>chapters.Contains(ch.ChapterId)))).ToListAsync();Require(links.Count>0,"上架前至少需要一支啟用影片。");foreach(var l in links){var vid=await db.VideoMaterials.FindAsync(l.VideoId);Require(vid?.PlaybackScope=="AssignedCourses"&&(!string.IsNullOrEmpty(vid.ExternalUrl)||await db.MediaJobs.AnyAsync(x=>x.Id==vid.ActiveMediaId&&x.State=="Ready")),"影片必須完成轉碼且允許課程播放。");}var rule=await db.CourseRules.Where(x=>x.CourseId==c.Id).OrderByDescending(x=>x.Version).FirstOrDefaultAsync();Require(rule!=null,"請先設定通過條件。");if(rule!.PassMode!="watch_only")Require(await db.ExamQuestions.CountAsync(x=>x.CourseId==c.Id&&x.Enabled&&!x.Deleted)>=c.DrawCount,"啟用題目不足抽題數。");}
   Note(h,"course.publish",c.Published,v.Published);c.Published=v.Published;if(!v.Published)await db.PlaybackGrants.Where(x=>x.CourseId==c.Id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));return Results.Ok();
  });
  g.MapPost("/archive",async(ArchiveInput v,TrainingDb db,HttpContext h)=>{Check(h,v.Revision);var c=Current(h);if(!v.Archived&&await CourseNames.Exists(db,c.Name,c.Id))return Results.Conflict(new{error="課程名稱已存在，請先修改名稱再恢復課程。"});if(!v.Archived&&await db.Courses.AnyAsync(x=>!x.Archived&&x.Code==c.Code&&x.Id!=c.Id))return Results.Conflict(new{error="課程編號已被使用，請先修改編號再恢復課程。"});c.Archived=v.Archived;if(v.Archived){c.Published=false;await db.PlaybackGrants.Where(x=>x.CourseId==c.Id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));}Note(h,"course.archive",!v.Archived,v.Archived,"保留學習與操作紀錄，可恢復");return Results.Ok();});
  g.MapGet("/progress",async(TrainingDb db,HttpContext h)=>Results.Ok(await Progress(db,h,false)));
  g.MapPost("/progress-reveal",async(RevisionInput v,TrainingDb db,HttpContext h)=>{Check(h,v.Revision);Note(h,"course.pii.reveal",null,null,"展開學員姓名與帳號");return Results.Ok(await Progress(db,h,true));});
  g.MapPost("/adjust-watch",async(AdjustInput v,TrainingDb db,HttpContext h)=>{Check(h,v.Revision);Require(!string.IsNullOrWhiteSpace(v.Reason)&&v.Reason.Length<=500&&v.Seconds is >=0 and <=36000000,"調整秒數或原因不正確。");var e=await db.Enrollments.SingleOrDefaultAsync(x=>x.Id==v.EnrollmentId&&x.CourseId==Current(h).Id);Require(e!=null,"選課紀錄不存在。");Require(e!.PassedUtc==null,"已完課紀錄不可調整。");var before=LearningRules.EffectiveSeconds(e);e.AdjustedSeconds=v.Seconds-e.WatchedSeconds;e.Revision++;await LearningRules.Complete(db,Current(h),e);Note(h,"course.watch.adjust",new{e.Id,seconds=before},new{seconds=v.Seconds},v.Reason);return Results.Ok();});
  g.MapGet("/progress.csv",async(TrainingDb db,HttpContext h,string? rounding)=>{if(rounding is not (null or "floor" or "ceil" or "round"))return Results.BadRequest(new{error="分鐘取整方式無效。"});var rows=await Progress(db,h,true);var csv=new List<IEnumerable<object?>>{new[]{"課程編號","課程名稱","姓名","帳號","服務單位","觀看秒數","觀看分鐘","成績","通過","通過日期","核定時數"}};csv.AddRange(rows.Select(x=>new object?[]{Current(h).Code,Current(h).Name,x.Name,x.Account,x.Organization,x.WatchSeconds,rounding=="ceil"?Math.Ceiling(x.WatchSeconds/60m):rounding=="round"?Math.Round(x.WatchSeconds/60m,0,MidpointRounding.AwayFromZero):Math.Floor(x.WatchSeconds/60m),x.Score,x.Passed?"Y":"N",x.PassedUtc,x.Hours}));db.PipelineAudits.Add(PipelineEndpoints.Audit(h,"course.progress.export",Current(h).Id,"","",rows.Count.ToString(),"匯出完整學習紀錄"));await db.SaveChangesAsync();return Results.File(Encoding.UTF8.GetBytes(CourseCsv.Write(csv)),"text/csv; charset=utf-8","learning-progress.csv");});
  g.MapGet("/audit-log",async(TrainingDb db,HttpContext h)=>Results.Ok(await db.PipelineAudits.Where(x=>x.CourseId==Current(h).Id).OrderByDescending(x=>x.Id).Take(200).Select(x=>new{x.CreatedUtc,x.ActorId,x.Action,x.Reason,x.Before,x.After}).ToListAsync()));
 }
 static async Task<IResult> Workspace(TrainingDb db,HttpContext h){var c=Current(h);var chapters=await db.CourseChapters.Where(x=>x.CourseId==c.Id).OrderBy(x=>x.Order).ToListAsync();var videos=await db.CourseVideos.Include(x=>x.Chapters).Where(x=>x.CourseId==c.Id).OrderBy(x=>x.Order).ToListAsync();var qs=await AdminSecurity.Check(h,"questions.read")==null?await db.ExamQuestions.Where(x=>x.CourseId==c.Id&&!x.Deleted).OrderBy(x=>x.Order).ToListAsync():new List<ExamQuestion>();return Results.Ok(new{assignedVideoIds=videos.Select(v=>v.VideoId),organizationIds=await db.CourseOrganizations.Where(x=>x.CourseId==c.Id).Select(x=>x.OrganizationId).ToArrayAsync(),course=c,chapters=chapters.Select(ch=>new{ch.Id,ch.Title,ch.Description,ch.Enabled,ch.Order,videos=videos.Where(v=>v.AllChapters||v.ChapterId==ch.Id||v.Chapters.Any(a=>a.ChapterId==ch.Id)).Select(v=>new{v.VideoId,v.Published,v.AvailableFrom,v.AvailableUntil,v.Subtitle,v.AllChapters})}),unassigned=videos.Where(v=>!v.AllChapters&&v.ChapterId==null&&v.Chapters.Count==0).Select(v=>v.VideoId),rule=await db.CourseRules.Where(x=>x.CourseId==c.Id).OrderByDescending(x=>x.Version).FirstOrDefaultAsync()??LearningRules.Legacy(c),questions=qs.Select(q=>new{q.Id,q.Type,q.Prompt,options=JsonSerializer.Deserialize<string[]>(q.OptionsJson),q.CorrectIndex,q.Score,q.Enabled,q.Explanation,q.Version})});}
 static async Task<IResult> SaveChapters(ChaptersInput v,TrainingDb db,HttpContext h){
  Check(h,v.Revision);var c=Current(h);Require(v.Chapters!=null&&v.Chapters.Length<=100,"最多 100 章。");var chapters=v.Chapters!;Require(chapters.All(x=>!string.IsNullOrWhiteSpace(x.Title)&&x.Title.Length<=200&&x.Description?.Length<=5000&&x.Videos!=null),"章節名稱、說明格式錯誤。");
  var old=await db.CourseChapters.Where(x=>x.CourseId==c.Id).ToListAsync();Require(chapters.Where(x=>x.Id!=0).Select(x=>x.Id).Distinct().Count()==chapters.Count(x=>x.Id!=0)&&chapters.All(x=>x.Id==0||old.Any(o=>o.Id==x.Id)),"章節不屬於此課程或重複。");
  var links=chapters.SelectMany(x=>x.Videos).ToArray();var ids=links.Select(x=>x.VideoId).Distinct().ToArray();Require(ids.Length<=100&&chapters.All(ch=>ch.Videos.Select(x=>x.VideoId).Distinct().Count()==ch.Videos.Length),"每門課程最多 100 支影片，同章節不可重複。");Require(links.All(x=>!(x.AvailableFrom>x.AvailableUntil)&&x.Subtitle?.Length<=500&&(x.Subtitle==""||(Uri.TryCreate(x.Subtitle,UriKind.Absolute,out var subtitle)&&subtitle.Scheme=="https"))),"影片日期或字幕欄位無效。");foreach(var videoId in ids)Require(await CatalogEndpoints.AccessibleVideo(videoId,db,h)!=null,"選用影片不存在或無權使用。");
  var oldLinks=await db.CourseVideos.Include(x=>x.Chapters).Where(x=>x.CourseId==c.Id).ToListAsync();
  db.RemoveRange(oldLinks.SelectMany(x=>x.Chapters));foreach(var l in oldLinks){l.Chapters.Clear();l.ChapterId=null;}
  db.CourseVideos.RemoveRange(oldLinks.Where(x=>!x.AllChapters&&!ids.Contains(x.VideoId)));await db.SaveChangesAsync();
  var mapped=new List<CourseChapter>();
  for(int i=0;i<chapters.Length;i++){var d=chapters[i];var ch=old.FirstOrDefault(x=>x.Id==d.Id)??new CourseChapter{CourseId=c.Id};ch.Title=d.Title.Trim();ch.Description=d.Description;ch.Enabled=d.Enabled;ch.Order=i;if(ch.Id==0)db.CourseChapters.Add(ch);await db.SaveChangesAsync();mapped.Add(ch);}
  foreach(var videoId in ids){var item=links.First(x=>x.VideoId==videoId);var link=oldLinks.FirstOrDefault(x=>x.VideoId==videoId)??new CourseVideo{CourseId=c.Id,VideoId=videoId};if(!oldLinks.Contains(link))db.CourseVideos.Add(link);link.Published=item.Published;link.AvailableFrom=item.AvailableFrom;link.AvailableUntil=item.AvailableUntil;link.Subtitle=item.Subtitle;link.Order=Array.FindIndex(chapters,ch=>ch.Videos.Any(v=>v.VideoId==videoId))*100;
   if(!link.AllChapters)for(int i=0;i<chapters.Length;i++)if(chapters[i].Videos.Any(v=>v.VideoId==videoId))link.Chapters.Add(new(){CourseId=c.Id,VideoId=videoId,ChapterId=mapped[i].Id});
  }
  db.CourseChapters.RemoveRange(old.Where(x=>!chapters.Any(d=>d.Id==x.Id)));await db.PlaybackGrants.Where(x=>x.CourseId==c.Id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));Note(h,"course.chapters",oldLinks.Select(x=>x.VideoId),v.Chapters,"儲存章節與影片排序");return Results.Ok();
 }
 static async Task<IResult> SaveRules(RuleInput v,TrainingDb db,HttpContext h){
  Check(h,v.Revision);var c=Current(h);Require((v.PassMode=="exam_only"?v.WatchMinutes>=0:v.WatchMinutes>0)&&v.WatchMinutes<=600000&&v.ScoreMin is >=0 and <=100&&v.RetakeLimit is >=0 and <=100&&v.ScorePolicy is "highest" or "latest" or "first"&&v.PassMode is "both" or "watch_only" or "exam_only"&&v.Scope is "new_only" or "all_unpassed"&&!string.IsNullOrWhiteSpace(v.Reason)&&v.Reason.Length<=500,"請檢查通過條件、套用範圍並填寫異動原因。");
  var es=await db.Enrollments.Where(x=>x.CourseId==c.Id).ToListAsync();foreach(var e in es)await LearningRules.Complete(db,c,e);
  var last=await db.CourseRules.Where(x=>x.CourseId==c.Id).OrderByDescending(x=>x.Version).FirstOrDefaultAsync();
  if(es.Any(x=>x.RuleId==null)){var legacy=LearningRules.Legacy(c);legacy.Version=(last?.Version??0)+1;db.CourseRules.Add(legacy);await db.SaveChangesAsync();foreach(var e in es.Where(x=>x.RuleId==null)){e.RuleId=legacy.Id;e.Revision++;}last=legacy;}
  var r=new CourseRule{CourseId=c.Id,Version=(last?.Version??0)+1,WatchSeconds=checked(v.WatchMinutes*60),ScoreMin=v.ScoreMin,ScorePolicy=v.ScorePolicy,RetakeLimit=v.RetakeLimit,PassMode=v.PassMode,Sequential=v.Sequential,RequireSurvey=v.RequireSurvey,Reason=v.Reason};db.CourseRules.Add(r);await db.SaveChangesAsync();
  if(v.Scope=="all_unpassed")foreach(var e in es.Where(x=>x.PassedUtc==null)){e.RuleId=r.Id;e.Revision++;await LearningRules.Complete(db,c,e);}
  c.RequiredSeconds=r.WatchSeconds;c.PassingScore=r.ScoreMin;Note(h,"course.rules",last,r,v.Scope+"："+v.Reason);return Results.Ok(new{version=r.Version});
 }
 static void ValidateQuestion(ManagedQuestionInput v){Require(v.Type is "single" or "tf"&&!string.IsNullOrWhiteSpace(v.Prompt)&&v.Prompt.Length<=5000&&v.Options!=null&&v.Options.Length==(v.Type=="tf"?2:4)&&v.Options.All(x=>!string.IsNullOrWhiteSpace(x)&&x.Length<=2000)&&v.CorrectIndex>=0&&v.CorrectIndex<v.Options.Length&&v.Score is >=1 and <=100&&v.Explanation?.Length<=5000,"題型、題幹、選項、答案或配分無效（單選 4 選項，是非 2 選項）。");}
 static void Apply(ExamQuestion q,ManagedQuestionInput v){q.Type=v.Type;q.Prompt=v.Prompt.Trim();q.OptionsJson=JsonSerializer.Serialize(v.Options);q.CorrectIndex=v.CorrectIndex;q.Score=v.Score;q.Explanation=v.Explanation;q.Enabled=v.Enabled;}
 static async Task<IResult> Import(ImportInput v,TrainingDb db,HttpContext h){Check(h,v.Revision);var rows=CourseCsv.Parse(v.Csv??"");Require(rows.Count>1&&rows[0].Select(x=>x.Trim('\uFEFF')).SequenceEqual(new[]{"type","prompt","A","B","C","D","answer","score","explanation"}),"CSV 標頭格式不符，請先下載題庫 CSV 作為範本。");var items=new List<ManagedQuestionInput>();foreach(var row in rows.Skip(1)){Require(row.Length==9&&int.TryParse(row[7],out _),"CSV 欄位數或配分錯誤。");var q=new ManagedQuestionInput{Type=row[0],Prompt=row[1],Options=row[0]=="tf"?row.Skip(2).Take(2).ToArray():row.Skip(2).Take(4).ToArray(),CorrectIndex=row[6].Length==1?char.ToUpperInvariant(row[6][0])-'A':-1,Score=int.Parse(row[7]),Explanation=row[8],Enabled=true};ValidateQuestion(q);items.Add(q);}var id=Current(h).Id;var order=await db.ExamQuestions.Where(x=>x.CourseId==id).MaxAsync(x=>(int?)x.Order)??0;foreach(var item in items){var q=new ExamQuestion{CourseId=id,Order=++order};Apply(q,item);db.ExamQuestions.Add(q);}Note(h,"course.questions.import",null,items.Count,"CSV 原子匯入");return Results.Ok(new{count=items.Count});}
 static async Task<List<ProgressRow>> Progress(TrainingDb db,HttpContext h,bool reveal){var c=Current(h);var rows=new List<ProgressRow>();foreach(var e in await db.Enrollments.Where(x=>x.CourseId==c.Id).ToListAsync()){var m=await db.Members.FindAsync(e.MemberId);if(m==null)continue;var rule=await LearningRules.Rule(db,c,e);var passed=await LearningRules.Complete(db,c,e);rows.Add(new(e.Id,reveal?m.Name:m.Name.Length>0?m.Name[..1]+"＊＊":"＊＊",reveal?m.Email:"＊＊＊@"+m.Email.Split('@').Last(),m.Organization,LearningRules.EffectiveSeconds(e),await LearningRules.Score(db,e,rule),passed,e.PassedUtc,passed?e.AwardedHours:0,rule.WatchSeconds,rule.ScoreMin,rule.Version));}await db.SaveChangesAsync();return rows;}
 sealed class StaleEdit:Exception{}
 public record ProgressRow(int EnrollmentId,string Name,string Account,string Organization,int WatchSeconds,int Score,bool Passed,DateTime? PassedUtc,decimal Hours,int RequiredSeconds,int ScoreMin,int RuleVersion);
}
public class RevisionInput {public int Revision {get;set;}}
public sealed class BasicInput:CourseDraft {public int? WatchMinutes {get;set;} public int? StandardScore {get;set;} public int[]? OrganizationIds {get;set;}  public DateTime? UnpublishDate {get;set;} public string VideoDescription {get;set;}="";}
public sealed class ChaptersInput:RevisionInput {public ChapterInput[] Chapters {get;set;}=[];}
public sealed class ChapterInput {public int Id {get;set;} public string Title {get;set;}="";public string Description {get;set;}="";public bool Enabled {get;set;}=true;public ChapterVideoInput[] Videos {get;set;}=[];}
public sealed class ChapterVideoInput {public int VideoId {get;set;} public bool Published {get;set;}=true;public DateTime? AvailableFrom {get;set;} public DateTime? AvailableUntil {get;set;} public string Subtitle {get;set;}="";}
public sealed class RuleInput:RevisionInput {public int WatchMinutes {get;set;} public int ScoreMin {get;set;}=60;public string ScorePolicy {get;set;}="highest";public int RetakeLimit {get;set;} public string PassMode {get;set;}="both";public bool Sequential {get;set;} public bool RequireSurvey {get;set;} public string Scope {get;set;}="all_unpassed";public string Reason {get;set;}="";}
public sealed class ManagedQuestionInput:RevisionInput {public int Id {get;set;} public string Type {get;set;}="single";public string Prompt {get;set;}="";public string[] Options {get;set;}=[];public int CorrectIndex {get;set;} public int Score {get;set;}=20;public string Explanation {get;set;}="";public bool Enabled {get;set;}=true;}
public sealed class QuestionDelete:RevisionInput {public int QuestionId {get;set;}}
public sealed class ExamSettings:RevisionInput {public int DrawCount {get;set;}=5;public int DurationMinutes {get;set;}=60;public bool ShuffleQuestions {get;set;}=true;public bool ShuffleOptions {get;set;}=true;}
public sealed class ImportInput:RevisionInput {public string Csv {get;set;}="";}
public sealed class PublishInput:RevisionInput {public bool Published {get;set;}}
public sealed class ArchiveInput:RevisionInput {public bool Archived {get;set;}}
public sealed class AdjustInput:RevisionInput {public int EnrollmentId {get;set;} public int Seconds {get;set;} public string Reason {get;set;}="";}


public sealed record VideoAssignment(int Revision,int VideoId,bool AllChapters,int[] ChapterIds);
