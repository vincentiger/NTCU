using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

// 學員選課、修課時數與線上考試歷程維護：跨課程查詢、分頁、CSV 匯出；加選／刪除選課、調整時數、刪除作答紀錄。所有異動與匯出都寫入 PipelineAudits。
public static class LearnerRecords
{
 public const int MaxPageSize=100,MaxExportRows=20000;

 sealed class EnrollmentRow{
  public int Id{get;init;}public int Revision{get;init;}public int MemberId{get;init;}public string Name{get;init;}="";public string Email{get;init;}="";public string Organization{get;init;}="";
  public int CourseId{get;init;}public string Code{get;init;}="";public string Course{get;init;}="";public DateTime EnrolledUtc{get;init;}public int WatchedSeconds{get;init;}public int AdjustedSeconds{get;init;}
  public int RequiredSeconds{get;init;}public int? RuleId{get;init;}public int BestScore{get;init;}public int PassingScore{get;init;}public DateTime? PassedUtc{get;init;}public decimal AwardedHours{get;init;}public DateTime? RevokedUtc{get;init;}
 }
 sealed class AttemptRow{
  public int Id{get;init;}public int MemberId{get;init;}public string Name{get;init;}="";public string Email{get;init;}="";public string Organization{get;init;}="";
  public int CourseId{get;init;}public string Code{get;init;}="";public string Course{get;init;}="";public int Score{get;init;}public int PassingScore{get;init;}public DateTime SubmittedUtc{get;init;}
 }

 static DateTime? Day(string? s)=>DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)?DateTime.SpecifyKind(d.AddHours(-8),DateTimeKind.Utc):null;
 static string Local(DateTime utc,string f="yyyy/MM/dd HH:mm")=>utc.AddHours(8).ToString(f,CultureInfo.InvariantCulture);
 static string Csv(string? value){var s=(value??"").TrimStart();if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 static string? Keyword(string? q){q=q?.Trim();return string.IsNullOrEmpty(q)?null:q.Length>100?q[..100]:q;}
 static (int page,int size) Paging(int? page,int? size)=>(Math.Max(1,page??1),Math.Clamp(size??20,1,MaxPageSize));
 static string? Reason(string? r){r=(r??"").Trim();return r.Length is 0 or >500?null:r;}

 static IQueryable<EnrollmentRow> Enrollments(TrainingDb db,string? q,int? courseId,string? status)
 {
  var query=from e in db.Enrollments.AsNoTracking() join c in db.Courses on e.CourseId equals c.Id join m in db.Members on e.MemberId equals m.Id
   where c.OwnerId==null||c.Published
   select new EnrollmentRow{Id=e.Id,Revision=e.Revision,MemberId=m.Id,Name=m.Name,Email=m.Email,Organization=m.Organization,CourseId=c.Id,Code=c.Code??"",Course=c.Name,EnrolledUtc=e.EnrolledUtc,
    WatchedSeconds=e.WatchedSeconds,AdjustedSeconds=e.AdjustedSeconds,RequiredSeconds=c.RequiredSeconds,RuleId=e.RuleId,BestScore=e.BestScore,PassingScore=c.PassingScore,PassedUtc=e.PassedUtc,AwardedHours=e.AwardedHours,RevokedUtc=e.CertificateRevokedUtc};
  if(courseId is int cid)query=query.Where(x=>x.CourseId==cid);
  if(status=="passed")query=query.Where(x=>x.PassedUtc!=null);else if(status=="progress")query=query.Where(x=>x.PassedUtc==null&&x.RevokedUtc==null);else if(status=="revoked")query=query.Where(x=>x.RevokedUtc!=null);
  if(Keyword(q) is string k)query=query.Where(x=>x.Name.Contains(k)||x.Email.Contains(k)||x.Organization.Contains(k)||x.Course.Contains(k)||x.Code.Contains(k));
  return query.OrderByDescending(x=>x.EnrolledUtc).ThenByDescending(x=>x.Id);
 }

 // 依各選課綁定的完成規則補上應修秒數與及格分數（規則版本可能與課程目前設定不同）。
 static async Task<List<object>> Shape(TrainingDb db,List<EnrollmentRow> rows)
 {
  var ruleIds=rows.Where(r=>r.RuleId!=null).Select(r=>r.RuleId!.Value).Distinct().ToList();
  var rules=await db.CourseRules.AsNoTracking().Where(r=>ruleIds.Contains(r.Id)).ToDictionaryAsync(r=>r.Id);
  return rows.Select(r=>{
   var rule=r.RuleId is int id?rules.GetValueOrDefault(id):null;
   var effective=Math.Max(0,r.WatchedSeconds+r.AdjustedSeconds);
   return (object)new{r.Id,r.Revision,r.MemberId,r.Name,r.Email,r.Organization,r.CourseId,r.Code,r.Course,r.EnrolledUtc,r.WatchedSeconds,r.AdjustedSeconds,effectiveSeconds=effective,
    requiredSeconds=rule?.WatchSeconds??r.RequiredSeconds,passingScore=rule?.ScoreMin??r.PassingScore,r.BestScore,r.PassedUtc,r.AwardedHours,r.RevokedUtc,
    status=r.PassedUtc!=null?"passed":r.RevokedUtc!=null?"revoked":"progress"};
  }).ToList();
 }

 static IQueryable<AttemptRow> Attempts(TrainingDb db,string? q,int? courseId,string? from,string? to)
 {
  var query=from a in db.ExamAttempts.AsNoTracking() join c in db.Courses on a.CourseId equals c.Id join m in db.Members on a.MemberId equals m.Id
   where c.OwnerId==null||c.Published
   select new AttemptRow{Id=a.Id,MemberId=m.Id,Name=m.Name,Email=m.Email,Organization=m.Organization,CourseId=c.Id,Code=c.Code??"",Course=c.Name,Score=a.Score,PassingScore=c.PassingScore,SubmittedUtc=a.SubmittedUtc};
  if(courseId is int cid)query=query.Where(x=>x.CourseId==cid);
  if(Day(from) is DateTime f)query=query.Where(x=>x.SubmittedUtc>=f);
  if(Day(to) is DateTime t){var end=t.AddDays(1);query=query.Where(x=>x.SubmittedUtc<end);}
  if(Keyword(q) is string k)query=query.Where(x=>x.Name.Contains(k)||x.Email.Contains(k)||x.Organization.Contains(k)||x.Course.Contains(k)||x.Code.Contains(k));
  return query.OrderByDescending(x=>x.SubmittedUtc).ThenByDescending(x=>x.Id);
 }

 static string StatusText(string s)=>s switch{"passed"=>"已通過","revoked"=>"證明已撤銷",_=>"修課中"};
 static string Minutes(int seconds)=>(seconds/60m).ToString("0.#",CultureInfo.InvariantCulture);

 public static void MapAdmin(RouteGroupBuilder admin)
 {
  admin.MapGet("/learner-record-options",async(TrainingDb db)=>Results.Ok(new{
   courses=await db.Courses.AsNoTracking().Where(c=>c.OwnerId==null||c.Published).OrderBy(c=>c.Archived).ThenBy(c=>c.Code).Select(c=>new{c.Id,c.Code,c.Name,c.Archived}).ToListAsync()}));

  admin.MapGet("/enrollments",async(string? q,int? courseId,string? status,int? page,int? size,TrainingDb db)=>{
   var (p,s)=Paging(page,size);var query=Enrollments(db,q,courseId,status);var total=await query.CountAsync();
   var pages=Math.Max(1,(total+s-1)/s);p=Math.Min(p,pages);
   return Results.Ok(new{total,page=p,size=s,rows=await Shape(db,await query.Skip((p-1)*s).Take(s).ToListAsync())});
  });
  admin.MapGet("/enrollments.csv",async(string? q,int? courseId,string? status,string? view,TrainingDb db,HttpContext http)=>{
   var rows=await Shape(db,await Enrollments(db,q,courseId,status).Take(MaxExportRows).ToListAsync());
   var hours=view=="hours";
   var csv=new StringBuilder(hours?"﻿課程編號,課程名稱,帳號,姓名,服務單位,系統觀看分鐘,人工調整分鐘,認列分鐘,應修分鐘,最佳成績,狀態,通過日期,核定時數\r\n":"﻿選課編號,課程編號,課程名稱,帳號,姓名,服務單位,選課時間,認列分鐘,最佳成績,狀態,通過日期,核定時數\r\n");
   foreach(dynamic r in rows){
    DateTime? passed=r.PassedUtc;int best=r.BestScore;
    var common=new[]{Csv(r.Code),Csv(r.Course),Csv(r.Email),Csv(r.Name),Csv(r.Organization)};
    var tail=new[]{best<0?"":best.ToString(CultureInfo.InvariantCulture),Csv(StatusText(r.status)),Csv(passed is null?"":Local(passed.Value,"yyyy/MM/dd")),((decimal)r.AwardedHours).ToString("0.##",CultureInfo.InvariantCulture)};
    if(hours)csv.AppendJoin(',',common.Concat(new[]{Minutes(r.WatchedSeconds),Minutes(r.AdjustedSeconds),Minutes(r.effectiveSeconds),Minutes(r.requiredSeconds)}).Concat(tail));
    else csv.AppendJoin(',',new[]{((int)r.Id).ToString(CultureInfo.InvariantCulture)}.Concat(common).Concat(new[]{Csv(Local(r.EnrolledUtc)),Minutes(r.effectiveSeconds)}).Concat(tail));
    csv.Append("\r\n");
   }
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,hours?"learning.hours.export":"enrollment.export",courseId,http.Request.QueryString.Value??"","",$"{rows.Count} 筆",hours?"匯出修課時數":"匯出學員選課"));
   await db.SaveChangesAsync();
   return Results.File(Encoding.UTF8.GetBytes(csv.ToString()),"text/csv; charset=utf-8",$"{(hours?"修課時數":"學員選課")}_{Local(DateTime.UtcNow,"yyyyMMdd")}.csv");
  });

  admin.MapPost("/enrollment-add",async(EnrollmentAddInput v,TrainingDb db,HttpContext http)=>{
   var reason=Reason(v.Reason);if(reason is null)return Results.BadRequest(new{error="請填寫加選原因（500 字內）。"});
   var account=(v.Account??"").Trim();if(account.Length is 0 or >256)return Results.BadRequest(new{error="請輸入學員 Email 或帳號。"});
   var lower=account.ToLowerInvariant();
   var members=await db.Members.Where(m=>m.Email.ToLower()==lower||(m.LoginName!=null&&m.LoginName.ToLower()==lower)).Take(2).ToListAsync();
   if(members.Count!=1)return Results.NotFound(new{error="找不到此 Email 或帳號的學員。"});
   var m=members[0];
   if(m.LearnerStatus!=LearnerStatuses.Approved)return Results.BadRequest(new{error="此學員尚未核可或已停權，不能加選。"});
   var c=await db.Courses.FirstOrDefaultAsync(x=>x.Id==v.CourseId&&(x.OwnerId==null||x.Published));
   if(c is null||c.Archived)return Results.NotFound(new{error="找不到此課程，或課程已封存。"});
   if(await db.Enrollments.AnyAsync(x=>x.MemberId==m.Id&&x.CourseId==c.Id))return Results.Conflict(new{error="此學員已選修這門課程。"});
   var rule=await db.CourseRules.Where(x=>x.CourseId==c.Id).OrderByDescending(x=>x.Version).FirstOrDefaultAsync();
   var e=new Enrollment{MemberId=m.Id,CourseId=c.Id,RuleId=rule?.Id};db.Enrollments.Add(e);c.Revision++;
   try{await db.SaveChangesAsync();}catch(DbUpdateException){return Results.Conflict(new{error="此學員已選修這門課程。"});}
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"enrollment.add",c.Id,$"enrollment:{e.Id}","",$"{m.Name}（{m.Email}）",reason));
   await db.SaveChangesAsync();
   return Results.Ok(new{id=e.Id,message=$"已替 {m.Name} 加選「{c.Name}」。"});
  });

  admin.MapPost("/enrollment-remove",async(EnrollmentEditInput v,TrainingDb db,HttpContext http)=>{
   var reason=Reason(v.Reason);if(reason is null)return Results.BadRequest(new{error="請填寫刪除原因（500 字內）。"});
   var (e,c,err)=await Load(db,v);if(err is not null)return err;
   // 只能刪除尚未開始研習的選課，以保留學習與作答紀錄。
   if(!await EnrollmentEligibility.CanCancelAsync(db,e!))return Results.Conflict(new{error="此選課已有觀看、測驗、問卷或完課紀錄，為保留學習歷程不可刪除；如需更正請調整時數或撤銷證明。"});
   var m=await db.Members.AsNoTracking().FirstAsync(x=>x.Id==e!.MemberId);
   db.VideoWatches.RemoveRange(await db.VideoWatches.Where(x=>x.EnrollmentId==e!.Id).ToListAsync());
   db.CourseReminderPreferences.RemoveRange(await db.CourseReminderPreferences.Where(x=>x.MemberId==e!.MemberId&&x.CourseId==e.CourseId).ToListAsync());
   db.Enrollments.Remove(e!);c!.Revision++;
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"enrollment.remove",c.Id,$"enrollment:{e!.Id}",$"{m.Name}（{m.Email}）","",reason));
   try{await db.SaveChangesAsync();}catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="此紀錄已被變更，請重新整理清單。"});}
   return Results.Ok(new{message="已刪除選課紀錄。"});
  });

  admin.MapPost("/enrollment-hours",async(EnrollmentHoursInput v,TrainingDb db,HttpContext http)=>{
   var reason=Reason(v.Reason);if(reason is null)return Results.BadRequest(new{error="請填寫調整原因（500 字內）。"});
   if(v.Minutes is not (>=0 and <=600000))return Results.BadRequest(new{error="認列分鐘需介於 0～600000。"});
   var (e,c,err)=await Load(db,v);if(err is not null)return err;
   if(e!.PassedUtc!=null)return Results.Conflict(new{error="已通過的選課不可調整時數；如需更正請先在「學員完成課程認證管理」撤銷證明。"});
   var seconds=(int)Math.Round(v.Minutes!.Value*60m);var before=LearningRules.EffectiveSeconds(e);
   if(seconds==before)return Results.BadRequest(new{error="時數沒有變更。"});
   e.AdjustedSeconds=seconds-e.WatchedSeconds;e.Revision++;
   var passed=await LearningRules.Complete(db,c!,e);
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"course.watch.adjust",c!.Id,$"enrollment:{e.Id}",JsonSerializer.Serialize(new{seconds=before}),JsonSerializer.Serialize(new{seconds,passed}),reason));
   try{await db.SaveChangesAsync();}catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="此紀錄已被變更，請重新整理清單。"});}
   return Results.Ok(new{message=passed?"已調整時數，學員已符合完課條件。":"已調整時數。"});
  });

  admin.MapGet("/exam-attempts",async(string? q,int? courseId,string? from,string? to,int? page,int? size,TrainingDb db)=>{
   var (p,s)=Paging(page,size);var query=Attempts(db,q,courseId,from,to);var total=await query.CountAsync();
   var pages=Math.Max(1,(total+s-1)/s);p=Math.Min(p,pages);
   return Results.Ok(new{total,page=p,size=s,rows=await query.Skip((p-1)*s).Take(s).ToListAsync()});
  });
  admin.MapGet("/exam-attempts.csv",async(string? q,int? courseId,string? from,string? to,TrainingDb db,HttpContext http)=>{
   var rows=await Attempts(db,q,courseId,from,to).Take(MaxExportRows).ToListAsync();
   var csv=new StringBuilder("﻿作答編號,交卷時間,課程編號,課程名稱,帳號,姓名,服務單位,成績,及格分數,是否及格\r\n");
   foreach(var r in rows)csv.AppendJoin(',',r.Id.ToString(CultureInfo.InvariantCulture),Csv(Local(r.SubmittedUtc)),Csv(r.Code),Csv(r.Course),Csv(r.Email),Csv(r.Name),Csv(r.Organization),
    r.Score.ToString(CultureInfo.InvariantCulture),r.PassingScore.ToString(CultureInfo.InvariantCulture),Csv(r.Score>=r.PassingScore?"及格":"未及格")).Append("\r\n");
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"exam.attempts.export",courseId,http.Request.QueryString.Value??"","",$"{rows.Count} 筆","匯出線上考試歷程"));
   await db.SaveChangesAsync();
   return Results.File(Encoding.UTF8.GetBytes(csv.ToString()),"text/csv; charset=utf-8",$"線上考試歷程_{Local(DateTime.UtcNow,"yyyyMMdd")}.csv");
  });
  admin.MapPost("/exam-attempt-delete",async(AttemptDeleteInput v,TrainingDb db,HttpContext http)=>{
   var reason=Reason(v.Reason);if(reason is null)return Results.BadRequest(new{error="請填寫刪除原因（500 字內）。"});
   var a=await db.ExamAttempts.FirstOrDefaultAsync(x=>x.Id==v.Id&&db.Courses.Any(c=>c.Id==x.CourseId&&(c.OwnerId==null||c.Published)));
   if(a is null)return Results.NotFound(new{error="找不到此作答紀錄。"});
   var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.MemberId==a.MemberId&&x.CourseId==a.CourseId);
   if(e?.PassedUtc!=null)return Results.Conflict(new{error="此學員已通過課程，刪除作答會影響證明；請先撤銷證明再刪除。"});
   db.ExamAttempts.Remove(a);
   if(e!=null){e.BestScore=await db.ExamAttempts.Where(x=>x.MemberId==a.MemberId&&x.CourseId==a.CourseId&&x.Id!=a.Id).Select(x=>(int?)x.Score).MaxAsync()??-1;e.Revision++;}
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"exam.attempt.delete",a.CourseId,$"attempt:{a.Id}",JsonSerializer.Serialize(new{a.MemberId,a.Score,submitted=Local(a.SubmittedUtc)}),"",reason));
   await db.SaveChangesAsync();
   return Results.Ok(new{message="已刪除作答紀錄。"});
  });
 }

 static async Task<(Enrollment?,Course?,IResult?)> Load(TrainingDb db,EnrollmentEditInput v)
 {
  var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.Id==v.EnrollmentId);
  var c=e is null?null:await db.Courses.FirstOrDefaultAsync(x=>x.Id==e.CourseId&&(x.OwnerId==null||x.Published));
  if(e is null||c is null)return (null,null,Results.NotFound(new{error="找不到此選課紀錄。"}));
  if(v.Revision!=e.Revision)return (null,null,Results.Conflict(new{error="此紀錄已被變更，請重新整理清單。"}));
  return (e,c,null);
 }
}
public sealed class EnrollmentAddInput{public string? Account{get;set;}public int CourseId{get;set;}public string? Reason{get;set;}}
public class EnrollmentEditInput{public int EnrollmentId{get;set;}public int Revision{get;set;}public string? Reason{get;set;}}
public sealed class EnrollmentHoursInput:EnrollmentEditInput{public decimal? Minutes{get;set;}}
public sealed class AttemptDeleteInput{public int Id{get;set;}public string? Reason{get;set;}}
