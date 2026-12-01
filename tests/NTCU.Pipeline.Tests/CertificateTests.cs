using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class CertificateTests
{
 static Member NewMember(string email,bool verified=true)=>new(){Name=email.Split('@')[0],Email=email,PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=verified};

 [Fact]
 public async Task Passed_enrollment_is_mailed_once_the_next_morning_and_revoked_or_old_passes_are_not()
 {
  await using var app=new PipelineFactory();
  using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
  var passed=new DateTime(2026,12,1,5,0,0,DateTimeKind.Utc);// 台灣 12/1 13:00
  var now=passed.AddHours(1);
  var ok=NewMember("cert-ok@example.test");var unverified=NewMember("cert-unverified@example.test",false);var old=NewMember("cert-old@example.test");var revoked=NewMember("cert-revoked@example.test");
  db.AddRange(ok,unverified,old,revoked);var c=new Course{Name="證明課程",Code="CERT-1",Published=true,RequiredSeconds=1,Hours=2};db.Add(c);await db.SaveChangesAsync();
  db.AddRange(new Enrollment{MemberId=ok.Id,CourseId=c.Id,PassedUtc=passed,AwardedHours=2},new Enrollment{MemberId=unverified.Id,CourseId=c.Id,PassedUtc=passed,AwardedHours=2},
   new Enrollment{MemberId=old.Id,CourseId=c.Id,PassedUtc=passed.AddDays(-10),AwardedHours=2},new Enrollment{MemberId=revoked.Id,CourseId=c.Id,CertificateRevokedUtc=passed});
  await db.SaveChangesAsync();

  await Certificates.ScheduleAsync(db,now);await Certificates.ScheduleAsync(db,now);
  var rows=await db.CertificateDeliveries.AsNoTracking().ToListAsync();
  Assert.Equal(2,rows.Count);
  var auto=Assert.Single(rows,x=>x.MemberId==ok.Id);
  Assert.Equal(CertificateDeliveryStatus.Pending,auto.Status);Assert.Equal(new DateTime(2026,12,2,0,0,0,DateTimeKind.Utc),auto.DueUtc);// 台灣 12/2 08:00
  Assert.Equal(CertificateDeliveryStatus.Skipped,Assert.Single(rows,x=>x.MemberId==unverified.Id).Status);

  var sent=new List<(string To,string Subject,string Body,string Key)>();
  Certificates.Sender sender=(to,s,b,k)=>{sent.Add((to,s,b,k));return Task.CompletedTask;};
  Assert.Equal(0,await Certificates.SendDueAsync(db,sender,"https://lms.example.test",now));
  Assert.Equal(1,await Certificates.SendDueAsync(db,sender,"https://lms.example.test",auto.DueUtc));
  Assert.Equal(0,await Certificates.SendDueAsync(db,sender,"https://lms.example.test",auto.DueUtc.AddMinutes(10)));
  var mail=Assert.Single(sent);
  Assert.Equal("cert-ok@example.test",mail.To);Assert.Contains("證明課程",mail.Subject);Assert.Contains("2026/12/01",mail.Body);Assert.Contains("2 小時",mail.Body);Assert.Equal($"certificate/{auto.Id}",mail.Key);
  var after=await db.CertificateDeliveries.AsNoTracking().SingleAsync(x=>x.Id==auto.Id);
  Assert.Equal(CertificateDeliveryStatus.Sent,after.Status);Assert.Equal(auto.DueUtc,after.SentUtc);Assert.Equal(1,after.Attempts);

  // Resend 失敗三次後標記為失敗。
  var e2=NewMember("cert-fail@example.test");db.Add(e2);await db.SaveChangesAsync();
  db.Add(new Enrollment{MemberId=e2.Id,CourseId=c.Id,PassedUtc=passed,AwardedHours=2});await db.SaveChangesAsync();
  await Certificates.ScheduleAsync(db,now);
  Certificates.Sender failing=(_,_,_,_)=>throw new MailDeliveryException();
  var t=auto.DueUtc;for(var i=0;i<4;i++){await Certificates.SendDueAsync(db,failing,null,t);t=t.AddMinutes(6);}
  var failed=await db.CertificateDeliveries.AsNoTracking().SingleAsync(x=>x.MemberId==e2.Id);
  Assert.Equal(CertificateDeliveryStatus.Failed,failed.Status);Assert.Equal(3,failed.Attempts);
 }

 [Fact]
 public async Task Admin_can_grant_update_revoke_export_with_audit_and_reviewer_is_read_only()
 {
  await using var app=new PipelineFactory();int enrollmentId,courseId;
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var learner=NewMember("cert-learner@example.test");db.Add(learner);
   var c=new Course{Name="核發課程",Code="CERT-2",Published=true,RequiredSeconds=600,Hours=3};db.Add(c);await db.SaveChangesAsync();courseId=c.Id;
   var e=new Enrollment{MemberId=learner.Id,CourseId=c.Id,WatchedSeconds=10};db.Add(e);await db.SaveChangesAsync();enrollmentId=e.Id;
  }
  using var admin=await app.Admin();
  var candidates=await admin.GetFromJsonAsync<JsonElement>($"/api/admin/certificate-candidates?courseId={courseId}");
  Assert.Equal(enrollmentId,candidates.EnumerateArray().Single().GetProperty("id").GetInt32());

  var r=await admin.PostAsJsonAsync("/api/admin/certificate-grant",new{enrollmentId,revision=1,reason="紙本補登"});Assert.Equal(HttpStatusCode.OK,r.StatusCode);
  var list=await admin.GetFromJsonAsync<JsonElement>("/api/admin/certificates");
  var row=list.GetProperty("rows").EnumerateArray().Single(x=>x.GetProperty("enrollmentId").GetInt32()==enrollmentId);
  Assert.Equal("issued",row.GetProperty("status").GetString());Assert.Equal(3m,row.GetProperty("awardedHours").GetDecimal());
  Assert.StartsWith("NTCU-",row.GetProperty("number").GetString());

  Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync("/api/admin/certificate-update",new{enrollmentId,revision=1,hours=2.5,reason="舊版本"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/certificate-update",new{enrollmentId,revision=2,hours=2.5,reason="時數更正"})).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/admin/certificate-revoke",new{enrollmentId,revision=3,reason=""})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/certificate-revoke",new{enrollmentId,revision=3,reason="資格不符"})).StatusCode);
  // 已撤銷的證明不可重寄。
  Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync("/api/admin/certificate-resend",new{enrollmentId,revision=4})).StatusCode);

  var csv=await admin.GetStringAsync("/api/admin/certificates.csv?status=revoked");
  Assert.Contains("證明編號,課程編號",csv);Assert.Contains("已撤銷",csv);Assert.Contains("資格不符",csv);

  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var e=await db.Enrollments.SingleAsync(x=>x.Id==enrollmentId);var c=await db.Courses.SingleAsync(x=>x.Id==courseId);
   Assert.Null(e.PassedUtc);Assert.NotNull(e.CertificateRevokedUtc);Assert.Equal(0m,e.AwardedHours);
   Assert.False(await LearningRules.Complete(db,c,e));// 撤銷後即使條件達成也不會自動恢復
   var actions=await db.PipelineAudits.Where(a=>a.Action.StartsWith("certificate.")).Select(a=>a.Action).ToListAsync();
   Assert.Equal(new[]{"certificate.export","certificate.granted","certificate.revoked","certificate.updated"},actions.Order().ToArray());
  }

  using var reviewer=await app.Admin("cert-reviewer@example.test","reviewer");
  Assert.Equal(HttpStatusCode.OK,(await reviewer.GetAsync("/api/admin/certificates")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/certificate-grant",new{enrollmentId,revision=5,reason="x"})).StatusCode);
 }

 [Fact]
 public async Task Resend_requires_configured_resend()
 {
  await using var app=new PipelineFactory();int enrollmentId;
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var learner=NewMember("cert-resend@example.test");db.Add(learner);var c=new Course{Name="重寄課程",Code="CERT-3",Published=true,RequiredSeconds=1,Hours=1};db.Add(c);await db.SaveChangesAsync();
   var e=new Enrollment{MemberId=learner.Id,CourseId=c.Id,PassedUtc=DateTime.UtcNow,AwardedHours=1};db.Add(e);await db.SaveChangesAsync();enrollmentId=e.Id;
  }
  using var admin=await app.Admin();
  var r=await admin.PostAsJsonAsync("/api/admin/certificate-resend",new{enrollmentId,revision=1});
  Assert.Equal(HttpStatusCode.ServiceUnavailable,r.StatusCode);
 }
}
