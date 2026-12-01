using System.Text;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

// 學習成果與證明：課程通過後「隔日」以 Resend 寄送研習證明通知；後台可查詢、人工核發、修改、撤銷、重寄與匯出，全部寫入稽核紀錄。
public static class Certificates
{
 public const int MaxAttempts=3;
 // 只替最近通過的紀錄排程自動寄送，避免上線時把歷史資料一次寄出。
 static readonly TimeSpan Lookback=TimeSpan.FromDays(3);

 public static DateTime Local(DateTime utc)=>utc.AddHours(8);
 public static string Number(int enrollmentId,DateTime passedUtc)=>$"NTCU-{Local(passedUtc):yyyy}-{enrollmentId:D6}";
 // 通過日（台灣時間）的隔日 sendHour 點。
 public static DateTime DueUtc(DateTime passedUtc,int sendHour)=>Local(passedUtc).Date.AddDays(1).AddHours(sendHour-8);
 static bool Deliverable(Member m)=>m.EmailVerified&&!m.Email.EndsWith(".invalid",StringComparison.OrdinalIgnoreCase);

 public static async Task ScheduleAsync(TrainingDb db,DateTime utc,int sendHour=8)
 {
  var since=utc-Lookback;
  var rows=await (from e in db.Enrollments join m in db.Members on e.MemberId equals m.Id
   where e.PassedUtc!=null&&e.PassedUtc>=since&&e.CertificateRevokedUtc==null
    &&!db.CertificateDeliveries.Any(d=>d.Kind=="auto"&&d.MemberId==e.MemberId&&d.CourseId==e.CourseId&&d.PassedUtc==e.PassedUtc)
   select new{e.MemberId,e.CourseId,Passed=e.PassedUtc!.Value,Member=m}).Take(500).ToListAsync();
  foreach(var r in rows){
   var ok=Deliverable(r.Member);
   var d=new CertificateDelivery{MemberId=r.MemberId,CourseId=r.CourseId,PassedUtc=r.Passed,Kind="auto",EmailTo=r.Member.Email,DueUtc=DueUtc(r.Passed,sendHour),CreatedUtc=utc,
    Status=ok?CertificateDeliveryStatus.Pending:CertificateDeliveryStatus.Skipped,Error=ok?null:"學員 Email 尚未驗證或無效，未寄送。"};
   db.Add(d);
   try{await db.SaveChangesAsync();}catch(DbUpdateException){db.Entry(d).State=EntityState.Detached;}
  }
 }

 public delegate Task Sender(string to,string subject,string body,string idempotencyKey);

 public static async Task<int> SendDueAsync(TrainingDb db,Sender send,string? baseUrl,DateTime utc)
 {
  var due=await db.CertificateDeliveries.AsNoTracking().Where(x=>x.Status==CertificateDeliveryStatus.Pending&&x.DueUtc<=utc&&x.Attempts<MaxAttempts&&(x.LeaseUntilUtc==null||x.LeaseUntilUtc<utc))
   .OrderBy(x=>x.DueUtc).Take(50).ToListAsync();
  int sent=0;
  foreach(var d in due){
   var info=await (from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id join m in db.Members on e.MemberId equals m.Id
    where e.MemberId==d.MemberId&&e.CourseId==d.CourseId select new{e.Id,e.PassedUtc,e.CertificateRevokedUtc,e.AwardedHours,c.Name,Member=m.Name,m.Email,m.EmailVerified}).FirstOrDefaultAsync();
   // 已撤銷、已重新判定或 Email 已變更：不寄送。
   if(info is null||info.PassedUtc is null||info.CertificateRevokedUtc!=null||(d.Kind=="auto"&&info.PassedUtc!=d.PassedUtc)||!info.EmailVerified||info.Email!=d.EmailTo){
    await db.CertificateDeliveries.Where(x=>x.Id==d.Id&&x.Status==CertificateDeliveryStatus.Pending).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Status,CertificateDeliveryStatus.Cancelled).SetProperty(x=>x.Error,"證明已撤銷、通過紀錄已變更或 Email 已變更，取消寄送。"));
    continue;
   }
   var lease=utc.AddMinutes(5);
   var claimed=await db.CertificateDeliveries.Where(x=>x.Id==d.Id&&x.Status==CertificateDeliveryStatus.Pending&&x.Attempts<MaxAttempts&&(x.LeaseUntilUtc==null||x.LeaseUntilUtc<utc))
    .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtc,lease).SetProperty(x=>x.Attempts,x=>x.Attempts+1));
   if(claimed!=1)continue;
   var passed=info.PassedUtc.Value;
   var subject=$"研習證明：{info.Name}";
   var body=$"{info.Member} 您好：\n\n恭喜您於 {Local(passed):yyyy/MM/dd} 完成「{info.Name}」線上研習。\n核定研習時數：{info.AwardedHours:0.##} 小時\n證明編號：{Number(info.Id,passed)}\n\n請登入原住民族教育師資研習平台{(baseUrl is null?"":$"（{baseUrl}/）")}，於「學習數據與研習證明」查看並列印研習證明。\n\n此信由系統自動寄出，請勿直接回覆。";
   try{
    await send(d.EmailTo,subject,body,$"certificate/{d.Id}");
    await db.CertificateDeliveries.Where(x=>x.Id==d.Id&&x.LeaseUntilUtc==lease).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Status,CertificateDeliveryStatus.Sent).SetProperty(x=>x.SentUtc,utc).SetProperty(x=>x.Error,(string?)null));
    sent++;
   }
   catch(MailDeliveryException){
    await db.CertificateDeliveries.Where(x=>x.Id==d.Id&&x.LeaseUntilUtc==lease).ExecuteUpdateAsync(s=>s
     .SetProperty(x=>x.Status,x=>x.Attempts>=MaxAttempts?CertificateDeliveryStatus.Failed:CertificateDeliveryStatus.Pending)
     .SetProperty(x=>x.Error,"郵件服務暫時無法寄送（Resend）。"));
   }
  }
  return sent;
 }

 sealed class Row{public int EnrollmentId{get;init;}public int Revision{get;init;}public int MemberId{get;init;}public string Name{get;init;}="";public string Email{get;init;}="";public string Organization{get;init;}="";
  public int CourseId{get;init;}public string Code{get;init;}="";public string Course{get;init;}="";public decimal CourseHours{get;init;}public DateTime? PassedUtc{get;init;}public decimal AwardedHours{get;init;}public DateTime? RevokedUtc{get;init;}public string? RevokeReason{get;init;}}

 static IQueryable<Row> Query(TrainingDb db)=>from e in db.Enrollments.AsNoTracking() join c in db.Courses on e.CourseId equals c.Id join m in db.Members on e.MemberId equals m.Id
  where (c.OwnerId==null||c.Published)&&(e.PassedUtc!=null||e.CertificateRevokedUtc!=null)
  select new Row{EnrollmentId=e.Id,Revision=e.Revision,MemberId=m.Id,Name=m.Name,Email=m.Email,Organization=m.Organization,CourseId=c.Id,Code=c.Code??"",Course=c.Name,CourseHours=c.Hours,PassedUtc=e.PassedUtc,AwardedHours=e.AwardedHours,RevokedUtc=e.CertificateRevokedUtc,RevokeReason=e.CertificateRevokeReason};

 static async Task<List<object>> Shape(TrainingDb db,List<Row> rows)
 {
  var keys=rows.Select(r=>r.EnrollmentId).ToHashSet();
  var members=rows.Select(r=>r.MemberId).Distinct().ToList();
  var deliveries=await db.CertificateDeliveries.AsNoTracking().Where(d=>members.Contains(d.MemberId)).OrderByDescending(d=>d.Id).ToListAsync();
  return rows.Select(r=>{
   var d=deliveries.FirstOrDefault(x=>x.MemberId==r.MemberId&&x.CourseId==r.CourseId);
   return (object)new{r.EnrollmentId,r.Revision,r.MemberId,r.Name,r.Email,r.Organization,r.CourseId,r.Code,r.Course,r.CourseHours,r.PassedUtc,r.AwardedHours,r.RevokedUtc,r.RevokeReason,
    status=r.RevokedUtc!=null?"revoked":"issued",number=r.PassedUtc is DateTime p?Number(r.EnrollmentId,p):null,
    mail=d is null?null:new{d.Id,d.Kind,d.Status,d.DueUtc,d.SentUtc,d.Attempts,d.Error,d.EmailTo}};
  }).ToList();
 }

 static async Task<List<Row>> Filter(TrainingDb db,string? q,int? courseId,string? status)
 {
  var query=Query(db);
  if(courseId is int cid)query=query.Where(x=>x.CourseId==cid);
  if(status=="issued")query=query.Where(x=>x.RevokedUtc==null);else if(status=="revoked")query=query.Where(x=>x.RevokedUtc!=null);
  q=q?.Trim();
  if(!string.IsNullOrEmpty(q)){if(q.Length>100)q=q[..100];query=query.Where(x=>x.Name.Contains(q)||x.Email.Contains(q)||x.Organization.Contains(q)||x.Course.Contains(q)||x.Code.Contains(q));}
  return await query.OrderByDescending(x=>x.PassedUtc??x.RevokedUtc).ThenByDescending(x=>x.EnrollmentId).Take(2000).ToListAsync();
 }

 static string Csv(string? value){var s=(value??"").TrimStart();if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 static readonly Dictionary<string,string> MailText=new(){["pending"]="待寄送",["sent"]="已寄送",["failed"]="寄送失敗",["skipped"]="未寄送",["cancelled"]="已取消"};

 static DateTime? ParseDate(string? date)=>DateOnly.TryParseExact(date,"yyyy-MM-dd",out var d)?d.ToDateTime(new TimeOnly(12,0)).AddHours(-8):null;

 public static void MapAdmin(RouteGroupBuilder admin)
 {
  admin.MapGet("/certificates",async(string? q,int? courseId,string? status,TrainingDb db,MailService mail)=>{
   var rows=await Filter(db,q,courseId,status);
   var courses=await (from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id where (c.OwnerId==null||c.Published)&&e.PassedUtc!=null select new{c.Id,c.Code,c.Name}).Distinct().OrderBy(x=>x.Code).ToListAsync();
   return Results.Ok(new{rows=await Shape(db,rows),courses,emailConfigured=mail.IsConfigured,limited=rows.Count>=2000});
  });
  admin.MapGet("/certificates.csv",async(string? q,int? courseId,string? status,TrainingDb db,HttpContext http)=>{
   var rows=await Shape(db,await Filter(db,q,courseId,status));
   var csv=new StringBuilder("﻿證明編號,課程編號,課程名稱,帳號,姓名,服務單位,通過日期,核定時數,認證狀態,撤銷原因,證明寄送狀態,寄送時間\r\n");
   foreach(dynamic r in rows){
    DateTime? passed=r.PassedUtc;dynamic? m=r.mail;
    csv.AppendJoin(',',Csv(r.number),Csv(r.Code),Csv(r.Course),Csv(r.Email),Csv(r.Name),Csv(r.Organization),Csv(passed is null?"":Local(passed.Value).ToString("yyyy/MM/dd")),
     ((decimal)r.AwardedHours).ToString("0.##"),Csv(r.status=="revoked"?"已撤銷":"已核發"),Csv(r.RevokeReason),Csv(m is null?"尚未排程":MailText.GetValueOrDefault((string)m.Status,(string)m.Status)),
     Csv(m?.SentUtc is DateTime s?Local(s).ToString("yyyy/MM/dd HH:mm"):"")).Append("\r\n");
   }
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"certificate.export",courseId,"certificates","",rows.Count.ToString(),"匯出學習成果與證明"));
   await db.SaveChangesAsync();
   return Results.File(Encoding.UTF8.GetBytes(csv.ToString()),"text/csv; charset=utf-8",$"研習證明_{Local(DateTime.UtcNow):yyyyMMdd}.csv");
  });
  // 人工核發的候選：已選修但尚未通過（含已撤銷）的學員。
  admin.MapGet("/certificate-candidates",async(int courseId,TrainingDb db)=>await (from e in db.Enrollments.AsNoTracking() join m in db.Members on e.MemberId equals m.Id join c in db.Courses on e.CourseId equals c.Id
   where e.CourseId==courseId&&e.PassedUtc==null&&(c.OwnerId==null||c.Published) orderby m.Name
   select new{e.Id,e.Revision,m.Name,m.Email,m.Organization,watched=e.WatchedSeconds+e.AdjustedSeconds,required=c.RequiredSeconds,e.BestScore,revoked=e.CertificateRevokedUtc!=null,courseHours=c.Hours}).Take(1000).ToListAsync());
  admin.MapGet("/certificate-courses",async(TrainingDb db)=>await db.Courses.AsNoTracking().Where(c=>(c.OwnerId==null||c.Published)&&!c.Archived).OrderBy(c=>c.Code).Select(c=>new{c.Id,c.Code,c.Name,c.Hours}).ToListAsync());
  admin.MapGet("/certificate-deliveries",async(int enrollmentId,TrainingDb db)=>{
   var e=await db.Enrollments.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==enrollmentId);
   if(e is null)return Results.NotFound(new{error="找不到此選課紀錄。"});
   return Results.Ok(await db.CertificateDeliveries.AsNoTracking().Where(d=>d.MemberId==e.MemberId&&d.CourseId==e.CourseId).OrderByDescending(d=>d.Id).Take(50).ToListAsync());
  });

  admin.MapPost("/certificate-grant",async(CertificateEditInput v,TrainingDb db,HttpContext http)=>{
   var (e,c,err)=await Load(db,v);if(err is not null)return err;
   if(e!.PassedUtc!=null)return Results.Conflict(new{error="此學員已取得證明，請重新整理清單。"});
   var reason=(v.Reason??"").Trim();if(reason.Length is 0 or >500)return Results.BadRequest(new{error="請填寫核發原因（500 字內）。"});
   var passed=v.PassedDate is null?DateTime.UtcNow:ParseDate(v.PassedDate);
   if(passed is null||passed>DateTime.UtcNow.AddDays(1))return Results.BadRequest(new{error="通過日期無效或晚於今天。"});
   var hours=v.Hours??c!.Hours;if(hours<0||hours>999)return Results.BadRequest(new{error="核定時數需介於 0～999。"});
   var before=Describe(e);
   e.PassedUtc=passed;e.AwardedHours=hours;e.CertificateRevokedUtc=null;e.CertificateRevokeReason=null;e.Revision++;
   return await Save(db,http,"certificate.granted",e,before,reason,passed>=DateTime.UtcNow.AddDays(-3)?"已核發研習證明，系統將於隔日寄送通知信。":"已核發研習證明。通過日期較早，不會自動寄信，如需通知請按「重寄」。");
  });
  admin.MapPost("/certificate-update",async(CertificateEditInput v,TrainingDb db,HttpContext http)=>{
   var (e,_,err)=await Load(db,v);if(err is not null)return err;
   if(e!.PassedUtc==null)return Results.Conflict(new{error="此證明已撤銷或尚未核發，請重新整理清單。"});
   var reason=(v.Reason??"").Trim();if(reason.Length is 0 or >500)return Results.BadRequest(new{error="請填寫修改原因（500 字內）。"});
   var passed=v.PassedDate is null?e.PassedUtc:ParseDate(v.PassedDate);
   if(passed is null||passed>DateTime.UtcNow.AddDays(1))return Results.BadRequest(new{error="通過日期無效或晚於今天。"});
   var hours=v.Hours??e.AwardedHours;if(hours<0||hours>999)return Results.BadRequest(new{error="核定時數需介於 0～999。"});
   if(Local(passed.Value).Date==Local(e.PassedUtc.Value).Date&&hours==e.AwardedHours)return Results.BadRequest(new{error="資料沒有變更。"});
   var before=Describe(e);
   // 同一天只改時數時保留原通過時間，避免重複排程自動寄送。
   if(Local(passed.Value).Date!=Local(e.PassedUtc.Value).Date)e.PassedUtc=passed;
   e.AwardedHours=hours;e.Revision++;
   return await Save(db,http,"certificate.updated",e,before,reason,"已更新研習證明資料。");
  });
  admin.MapPost("/certificate-revoke",async(CertificateEditInput v,TrainingDb db,HttpContext http)=>{
   var (e,_,err)=await Load(db,v);if(err is not null)return err;
   if(e!.PassedUtc==null)return Results.Conflict(new{error="此證明已撤銷，請重新整理清單。"});
   var reason=(v.Reason??"").Trim();if(reason.Length is 0 or >500)return Results.BadRequest(new{error="請填寫撤銷原因（500 字內）。"});
   var before=Describe(e);
   e.PassedUtc=null;e.AwardedHours=0;e.CertificateRevokedUtc=DateTime.UtcNow;e.CertificateRevokeReason=reason;e.Revision++;
   var result=await Save(db,http,"certificate.revoked",e,before,reason,"已撤銷研習證明，學員將無法再下載此證明。");
   await db.CertificateDeliveries.Where(d=>d.MemberId==e.MemberId&&d.CourseId==e.CourseId&&d.Status==CertificateDeliveryStatus.Pending)
    .ExecuteUpdateAsync(s=>s.SetProperty(d=>d.Status,CertificateDeliveryStatus.Cancelled).SetProperty(d=>d.Error,"證明已撤銷，取消寄送。"));
   return result;
  });
  admin.MapPost("/certificate-resend",async(CertificateEditInput v,TrainingDb db,HttpContext http,MailService mail)=>{
   var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.Id==v.EnrollmentId);
   if(e is null)return Results.NotFound(new{error="找不到此選課紀錄。"});
   if(e.PassedUtc is null)return Results.Conflict(new{error="此證明已撤銷或尚未核發，無法寄送。"});
   var m=await db.Members.FindAsync(e.MemberId);
   if(m is null||!Deliverable(m))return Results.BadRequest(new{error="學員 Email 尚未驗證或無效，無法寄送。"});
   if(!mail.IsConfigured)return Results.Json(new{error="郵件服務（Resend）尚未設定，無法寄送。"},statusCode:503);
   if(await db.CertificateDeliveries.AnyAsync(d=>d.MemberId==e.MemberId&&d.CourseId==e.CourseId&&d.Status==CertificateDeliveryStatus.Pending&&d.Kind=="manual"))
    return Results.Conflict(new{error="已有一封待寄送的重寄通知，請稍後再試。"});
   var now=DateTime.UtcNow;
   db.CertificateDeliveries.Add(new CertificateDelivery{MemberId=e.MemberId,CourseId=e.CourseId,PassedUtc=e.PassedUtc.Value,Kind="manual",EmailTo=m.Email,DueUtc=now,CreatedUtc=now,RequestedBy=AdminSecurity.MemberId(http.User)});
   db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"certificate.resend",e.CourseId,"enrollment:"+e.Id,"",m.Email,(v.Reason??"").Trim()));
   await db.SaveChangesAsync();
   return Results.Ok(new{message="已排入重寄，約 1 分鐘內寄出。"});
  });
 }

 static string Describe(Enrollment e)=>e.PassedUtc is DateTime p?$"通過 {Local(p):yyyy/MM/dd}，時數 {e.AwardedHours:0.##}":e.CertificateRevokedUtc!=null?"已撤銷":"未通過";

 static async Task<(Enrollment?,Course?,IResult?)> Load(TrainingDb db,CertificateEditInput v)
 {
  var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.Id==v.EnrollmentId);
  var c=e is null?null:await db.Courses.FirstOrDefaultAsync(x=>x.Id==e.CourseId&&(x.OwnerId==null||x.Published));
  if(e is null||c is null)return (null,null,Results.NotFound(new{error="找不到此選課紀錄。"}));
  if(v.Revision!=e.Revision)return (null,null,Results.Conflict(new{error="此紀錄已被變更，請重新整理清單。"}));
  return (e,c,null);
 }

 static async Task<IResult> Save(TrainingDb db,HttpContext http,string action,Enrollment e,string before,string reason,string message)
 {
  db.PipelineAudits.Add(PipelineEndpoints.Audit(http,action,e.CourseId,"enrollment:"+e.Id,before,Describe(e),reason));
  try{await db.SaveChangesAsync();}catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="此紀錄已被變更，請重新整理清單。"});}
  return Results.Ok(new{message,revision=e.Revision});
 }
}
public sealed record CertificateEditInput(int EnrollmentId,int Revision,string? PassedDate,decimal? Hours,string? Reason);

public sealed class CertificateMailService(IServiceScopeFactory scopes,IConfiguration config,ILogger<CertificateMailService> log):BackgroundService
{
 protected override async Task ExecuteAsync(CancellationToken ct){
  if(!config.GetValue("Certificates:Enabled",true))return;
  var hour=Math.Clamp(config.GetValue("Certificates:SendHourTaiwan",8),0,23);
  while(!ct.IsCancellationRequested){
   try{
    using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var mail=scope.ServiceProvider.GetRequiredService<MailService>();var now=DateTime.UtcNow;
    await Certificates.ScheduleAsync(db,now,hour);
    // 未設定 Resend 時保留待寄送，設定後自動補寄。
    if(mail.IsConfigured)await Certificates.SendDueAsync(db,(to,s,b,k)=>mail.SendAsync(to,s,b,k),mail.PublicBaseUrl,now);
   }
   catch(Exception e)when(!ct.IsCancellationRequested){log.LogError(e,"Certificate mail scan failed");}
   try{await Task.Delay(TimeSpan.FromMinutes(1),ct);}catch(OperationCanceledException){break;}
  }
 }
}
