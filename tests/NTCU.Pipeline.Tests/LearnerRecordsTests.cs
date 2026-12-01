using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class LearnerRecordsTests
{
 static async Task<(int courseId,int memberId,int otherId)> Seed(PipelineFactory app)
 {
  using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
  var a=new Member{Name="選課甲",Email="enrol-a@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true,LearnerStatus=LearnerStatuses.Approved,Organization="測試國小"};
  var b=new Member{Name="選課乙",Email="enrol-b@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true,LearnerStatus=LearnerStatuses.Approved};
  var c=new Course{Name="選課測試課",Code="ENR-1",Published=true,RequiredSeconds=600,PassingScore=60,Hours=2};
  db.AddRange(a,b,c);await db.SaveChangesAsync();
  db.Add(new Enrollment{MemberId=b.Id,CourseId=c.Id,WatchedSeconds=120,BestScore=40});
  db.Add(new ExamAttempt{MemberId=b.Id,CourseId=c.Id,Score=40,SubmittedUtc=new DateTime(2026,11,20,2,0,0,DateTimeKind.Utc)});
  db.Add(new ExamAttempt{MemberId=b.Id,CourseId=c.Id,Score=30,SubmittedUtc=new DateTime(2026,11,21,2,0,0,DateTimeKind.Utc)});
  await db.SaveChangesAsync();
  return (c.Id,a.Id,b.Id);
 }

 [Fact]
 public async Task Admin_can_add_remove_enrollment_adjust_hours_and_maintain_attempts_with_audit()
 {
  await using var app=new PipelineFactory();var (courseId,_,_)=await Seed(app);
  using var admin=await app.Admin();

  // 加選：需原因；重複加選被擋。
  Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/admin/enrollment-add",new{account="enrol-a@example.test",courseId,reason=""})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/enrollment-add",new{account="ENROL-A@example.test",courseId,reason="補登報名"})).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync("/api/admin/enrollment-add",new{account="enrol-a@example.test",courseId,reason="補登報名"})).StatusCode);

  var list=await admin.GetFromJsonAsync<JsonElement>($"/api/admin/enrollments?courseId={courseId}&q="+Uri.EscapeDataString("測試國小"));
  Assert.Equal(1,list.GetProperty("total").GetInt32());
  var a=list.GetProperty("rows")[0];Assert.Equal("progress",a.GetProperty("status").GetString());

  // 調整乙的時數到 10 分鐘（未達考試及格，不會通過）。
  var all=await admin.GetFromJsonAsync<JsonElement>($"/api/admin/enrollments?courseId={courseId}");
  Assert.Equal(2,all.GetProperty("total").GetInt32());
  var b=all.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("name").GetString()=="選課乙");
  Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/enrollment-hours",new{enrollmentId=b.GetProperty("id").GetInt32(),revision=b.GetProperty("revision").GetInt32(),minutes=10,reason="補登實體課時數"})).StatusCode);
  // 舊版本號被擋。
  Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync("/api/admin/enrollment-hours",new{enrollmentId=b.GetProperty("id").GetInt32(),revision=b.GetProperty("revision").GetInt32(),minutes=12,reason="再調"})).StatusCode);
  // 已有學習紀錄的選課不可刪除；未開始研習的可以。
  Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync("/api/admin/enrollment-remove",new{enrollmentId=b.GetProperty("id").GetInt32(),revision=b.GetProperty("revision").GetInt32()+1,reason="誤加"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/enrollment-remove",new{enrollmentId=a.GetProperty("id").GetInt32(),revision=a.GetProperty("revision").GetInt32(),reason="誤加"})).StatusCode);

  // 作答歷程：日期篩選、刪除後重新計算最佳成績。
  var attempts=await admin.GetFromJsonAsync<JsonElement>($"/api/admin/exam-attempts?courseId={courseId}&from=2026-11-20&to=2026-11-20");
  Assert.Equal(1,attempts.GetProperty("total").GetInt32());
  Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/exam-attempt-delete",new{id=attempts.GetProperty("rows")[0].GetProperty("id").GetInt32(),reason="重複交卷"})).StatusCode);

  var hoursCsv=await admin.GetStringAsync($"/api/admin/enrollments.csv?courseId={courseId}&view=hours");
  Assert.StartsWith("﻿課程編號,課程名稱,帳號,姓名,服務單位,系統觀看分鐘,人工調整分鐘,認列分鐘",hoursCsv);Assert.Contains(",2,8,10,10,30,",hoursCsv);
  Assert.Contains("選課乙",await admin.GetStringAsync($"/api/admin/exam-attempts.csv?courseId={courseId}"));

  using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
  var e=await db.Enrollments.AsNoTracking().SingleAsync(x=>x.CourseId==courseId);
  Assert.Equal(600,LearningRules.EffectiveSeconds(e));Assert.Equal(30,e.BestScore);Assert.Null(e.PassedUtc);
  var actions=await db.PipelineAudits.AsNoTracking().Where(x=>x.CourseId==courseId).Select(x=>x.Action).ToListAsync();
  foreach(var act in new[]{"enrollment.add","enrollment.remove","course.watch.adjust","exam.attempt.delete","learning.hours.export","exam.attempts.export"})Assert.Contains(act,actions);
 }

 [Fact]
 public async Task Learning_readers_can_query_but_only_learning_write_can_change()
 {
  await using var app=new PipelineFactory();var (courseId,_,_)=await Seed(app);
  using var reviewer=await app.Admin("records-reviewer@example.test","reviewer");
  Assert.Equal(HttpStatusCode.OK,(await reviewer.GetAsync("/api/admin/enrollments")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await reviewer.GetAsync("/api/admin/exam-attempts")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/enrollment-add",new{account="enrol-a@example.test",courseId,reason="x"})).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/exam-attempt-delete",new{id=1,reason="x"})).StatusCode);
  using var support=await app.Admin("records-support@example.test","support");
  Assert.Equal(HttpStatusCode.Forbidden,(await support.GetAsync("/api/admin/enrollments")).StatusCode);
 }
}
