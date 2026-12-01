using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

// 循跡紀錄查詢：依日期、操作類型、操作者、課程與關鍵字查詢 PipelineAudits，可分頁與匯出 CSV（匯出本身也留稽核）。
public static class AuditLogs
{
 public const int MaxPageSize=100,MaxExportRows=20000;

 static readonly Dictionary<string,string> Labels=new(StringComparer.OrdinalIgnoreCase){
  ["auth.login"]="登入",["auth.logout"]="登出",["auth.failed"]="登入失敗",
  ["admin.provisioned"]="建立管理員帳號",["admin.development_configured"]="開發環境管理員設定",
  ["registration.submitted"]="註冊申請送出",["registration.approved"]="註冊審核通過",["registration.rejected"]="註冊審核退回",["registration.role_updated"]="註冊角色變更",
  ["course.created"]="新增課程",["course.basic"]="課程基本資料",["course.updated"]="課程更新",["course.deleted"]="刪除課程",["course.archive"]="課程封存",["course.publish"]="課程發布",
  ["course.chapters"]="課程章節",["course.classification"]="課程分類",["course.rules"]="課程完成規則",["course.exam-settings"]="測驗設定",["course.management"]="課程管理",
  ["course.question"]="題目維護",["course.question.deleted"]="刪除題目",["course.questions.import"]="題庫匯入",["course.questions.export"]="題庫匯出",
  ["course.video.assignment"]="課程影片指派",["course.local-import"]="本機課程匯入",["course.pii.reveal"]="檢視個資",["course.progress.export"]="學習進度匯出",["course.watch.adjust"]="觀看時數調整",
  ["media.uploaded"]="影音上傳",["media.processing"]="影音轉檔中",["media.ready"]="影音轉檔完成",["media.failed"]="影音轉檔失敗",["media.retry"]="影音重新轉檔",["media.authorized"]="影音授權",["media.audio-compatibility-repair"]="影音音軌修復",
  ["video.created"]="新增影片",["video.updated"]="影片更新",["video.retry"]="影片重新轉檔",["video.authorized"]="影片授權",
  ["catalog.file.uploaded"]="教材檔案上傳",["catalog.file.settings"]="教材檔案設定",
  ["directory.tags"]="標籤管理",["directory.organizations"]="單位管理",["directory.teachers"]="教師管理",
  ["learner.suspended"]="學員停權",["learner.restored"]="學員復權",["learner.rejected"]="學員退回",["learner.enrollment.cancel"]="取消選課",
  ["learning.watch.test-completion"]="測試完成觀看",
  ["certificate.granted"]="人工核發證明",["certificate.updated"]="修改證明",["certificate.revoked"]="撤銷證明",["certificate.resent"]="重寄證明",["certificate.resend"]="重寄證明",["certificate.export"]="證明匯出",
  ["audit.export"]="循跡紀錄匯出",
  ["enrollment.add"]="後台加選",["enrollment.remove"]="刪除選課",["enrollment.export"]="學員選課匯出",["learning.hours.export"]="修課時數匯出",
  ["exam.attempt.delete"]="刪除作答紀錄",["exam.attempts.export"]="考試歷程匯出",
 };
 public static string Label(string action)=>Labels.TryGetValue(action,out var l)?l:action;

 sealed class Row{
  public long Id{get;init;} public DateTime CreatedUtc{get;init;} public int? ActorId{get;init;} public string? ActorName{get;init;} public string? ActorEmail{get;init;}
  public string Action{get;init;}=""; public int? CourseId{get;init;} public string? CourseName{get;init;} public string Target{get;init;}=""; public string Before{get;init;}="";
  public string After{get;init;}=""; public string Reason{get;init;}=""; public string Result{get;init;}=""; public string SourceIp{get;init;}=""; public string CorrelationId{get;init;}="";
 }

 static DateTime? Day(string? s)=>DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)?DateTime.SpecifyKind(d.AddHours(-8),DateTimeKind.Utc):null;

 static IQueryable<Row> Query(TrainingDb db,HttpRequest req)
 {
  var q=db.PipelineAudits.AsNoTracking().AsQueryable();
  var from=Day(req.Query["from"]);var to=Day(req.Query["to"]);
  if(from is not null)q=q.Where(a=>a.CreatedUtc>=from);
  if(to is not null){var end=to.Value.AddDays(1);q=q.Where(a=>a.CreatedUtc<end);}
  var action=req.Query["action"].ToString();
  if(action.EndsWith(".*"))
  {var prefix=action[..^1];q=q.Where(a=>a.Action.StartsWith(prefix));}
  else if(action.Length>0)q=q.Where(a=>a.Action==action);
  if(int.TryParse(req.Query["actorId"],out var actor))q=q.Where(a=>a.ActorId==actor);
  if(int.TryParse(req.Query["courseId"],out var course))q=q.Where(a=>a.CourseId==course);
  var keyword=req.Query["q"].ToString().Trim();
  if(keyword.Length>0){
   // 關鍵字也比對中文操作名稱，例如輸入「撤銷」可找到 certificate.revoked。
   var codes=Labels.Where(x=>x.Value.Contains(keyword)).Select(x=>x.Key).ToList();
   q=q.Where(a=>a.Action.Contains(keyword)||a.Target.Contains(keyword)||a.Reason.Contains(keyword)||a.Before.Contains(keyword)||a.After.Contains(keyword)||a.SourceIp.Contains(keyword)||codes.Contains(a.Action)
    ||db.Members.Any(m=>m.Id==a.ActorId&&(m.Name.Contains(keyword)||m.Email.Contains(keyword)))||db.Courses.Any(c=>c.Id==a.CourseId&&c.Name.Contains(keyword)));
  }
  return from a in q
   join m in db.Members on a.ActorId equals m.Id into ms from m in ms.DefaultIfEmpty()
   join c in db.Courses on a.CourseId equals c.Id into cs from c in cs.DefaultIfEmpty()
   select new Row{Id=a.Id,CreatedUtc=a.CreatedUtc,ActorId=a.ActorId,ActorName=m!=null?m.Name:null,ActorEmail=m!=null?m.Email:null,Action=a.Action,CourseId=a.CourseId,CourseName=c!=null?c.Name:null,
    Target=a.Target,Before=a.Before,After=a.After,Reason=a.Reason,Result=a.Result,SourceIp=a.SourceIp,CorrelationId=a.CorrelationId};
 }

 static object View(Row r)=>new{r.Id,r.CreatedUtc,r.ActorId,r.ActorName,r.ActorEmail,r.Action,ActionLabel=Label(r.Action),r.CourseId,r.CourseName,r.Target,r.Before,r.After,r.Reason,r.Result,r.SourceIp,r.CorrelationId};

 public static void MapAdmin(RouteGroupBuilder admin)
 {
  admin.MapGet("/audit-logs",async(TrainingDb db,HttpRequest req)=>{
   var size=Math.Clamp(int.TryParse(req.Query["size"],out var s)?s:20,1,MaxPageSize);
   var page=Math.Max(1,int.TryParse(req.Query["page"],out var p)?p:1);
   var q=Query(db,req);
   var total=await q.CountAsync();
   var rows=await q.OrderByDescending(x=>x.Id).Skip((page-1)*size).Take(size).ToListAsync();
   return Results.Ok(new{total,page,size,rows=rows.Select(View)});
  });
  // 篩選選項：實際出現過的操作類型、操作者與課程。
  admin.MapGet("/audit-log-options",async(TrainingDb db)=>{
   var actions=await db.PipelineAudits.AsNoTracking().GroupBy(a=>a.Action).Select(g=>new{Code=g.Key,Count=g.Count()}).ToListAsync();
   var actors=await (from id in db.PipelineAudits.Where(a=>a.ActorId!=null).Select(a=>a.ActorId).Distinct() join m in db.Members on id equals m.Id select new{m.Id,m.Name,m.Email}).ToListAsync();
   var courses=await (from id in db.PipelineAudits.Where(a=>a.CourseId!=null).Select(a=>a.CourseId).Distinct() join c in db.Courses on id equals c.Id select new{c.Id,c.Name,c.Code}).ToListAsync();
   return Results.Ok(new{
    actions=actions.Select(a=>new{a.Code,Label=Label(a.Code),a.Count}).OrderBy(a=>a.Code,StringComparer.Ordinal),
    actors=actors.OrderBy(a=>a.Name,StringComparer.Ordinal),courses=courses.OrderBy(c=>c.Code,StringComparer.Ordinal)});
  });
  admin.MapGet("/audit-logs.csv",async(TrainingDb db,HttpContext http)=>{
   var rows=await Query(db,http.Request).OrderByDescending(x=>x.Id).Take(MaxExportRows).ToListAsync();
   var csv=new StringBuilder("﻿編號,時間(台灣),操作代碼,操作,操作者,操作者Email,課程,對象,原因,結果,異動前,異動後,來源IP,追蹤碼\r\n");
   foreach(var r in rows)csv.AppendJoin(',',r.Id,Csv(r.CreatedUtc.AddHours(8).ToString("yyyy/MM/dd HH:mm:ss",CultureInfo.InvariantCulture)),Csv(r.Action),Csv(Label(r.Action)),
    Csv(r.ActorName??(r.ActorId?.ToString()??"系統")),Csv(r.ActorEmail),Csv(r.CourseName),Csv(r.Target),Csv(r.Reason),Csv(r.Result),Csv(r.Before),Csv(r.After),Csv(r.SourceIp),Csv(r.CorrelationId)).Append("\r\n");
   var filter=string.Join("&",http.Request.Query.Where(x=>x.Value.ToString().Length>0).Select(x=>$"{x.Key}={x.Value}"));
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"audit.export",null,filter.Length>0?filter:"全部","",$"{rows.Count} 筆",""));
   await db.SaveChangesAsync();
   return Results.File(Encoding.UTF8.GetBytes(csv.ToString()),"text/csv; charset=utf-8",$"audit-logs-{DateTime.UtcNow.AddHours(8):yyyyMMdd-HHmm}.csv");
  });
 }

 static string Csv(string? value){var s=(value??"").TrimStart();if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
}
