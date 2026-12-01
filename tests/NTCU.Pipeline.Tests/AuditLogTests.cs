using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class AuditLogTests
{
 [Fact]
 public async Task Admin_can_filter_page_and_export_audit_logs_and_export_is_audited()
 {
  await using var app=new PipelineFactory();int courseId,actorId;
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var actor=new Member{Name="稽核測試者",Email="audit-actor@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true};db.Add(actor);
   var c=new Course{Name="稽核課程",Code="AUD-1",Published=true,RequiredSeconds=1};db.Add(c);await db.SaveChangesAsync();courseId=c.Id;actorId=actor.Id;
   var day=new DateTime(2026,11,10,2,0,0,DateTimeKind.Utc);// 台灣 11/10 10:00
   for(var i=0;i<25;i++)db.Add(new PipelineAudit{CreatedUtc=day.AddMinutes(i),ActorId=actor.Id,Action="course.basic",CourseId=c.Id,Target=$"course-{i}",Reason=i==7?"=HYPERLINK(\"x\")":"例行修改"});
   db.Add(new PipelineAudit{CreatedUtc=day.AddDays(-5),ActorId=actor.Id,Action="certificate.revoked",CourseId=c.Id,Target="enrollment=1",Reason="資格不符"});
   await db.SaveChangesAsync();
  }
  using var admin=await app.Admin();

  var page2=await admin.GetFromJsonAsync<JsonElement>($"/api/admin/audit-logs?from=2026-11-10&to=2026-11-10&courseId={courseId}&page=2&size=10");
  Assert.Equal(25,page2.GetProperty("total").GetInt32());
  var rows=page2.GetProperty("rows").EnumerateArray().ToArray();
  Assert.Equal(10,rows.Length);Assert.Equal("course-14",rows[0].GetProperty("target").GetString());// 依時間新到舊
  Assert.Equal("課程基本資料",rows[0].GetProperty("actionLabel").GetString());
  Assert.Equal("稽核測試者",rows[0].GetProperty("actorName").GetString());Assert.Equal("稽核課程",rows[0].GetProperty("courseName").GetString());

  // 操作類型（含群組前綴）、操作者與中文關鍵字。
  Assert.Equal(1,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/audit-logs?action=certificate.revoked")).GetProperty("total").GetInt32());
  Assert.Equal(1,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/audit-logs?action=certificate.*")).GetProperty("total").GetInt32());
  Assert.Equal(26,(await admin.GetFromJsonAsync<JsonElement>($"/api/admin/audit-logs?actorId={actorId}")).GetProperty("total").GetInt32());
  Assert.Equal(1,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/audit-logs?q="+Uri.EscapeDataString("撤銷"))).GetProperty("total").GetInt32());
  Assert.Equal(26,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/audit-logs?q="+Uri.EscapeDataString("稽核測試者"))).GetProperty("total").GetInt32());
  Assert.Equal(0,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/audit-logs?from=2026-11-11&action=certificate.revoked")).GetProperty("total").GetInt32());

  var options=await admin.GetFromJsonAsync<JsonElement>("/api/admin/audit-log-options");
  Assert.Contains(options.GetProperty("actions").EnumerateArray(),a=>a.GetProperty("code").GetString()=="certificate.revoked"&&a.GetProperty("label").GetString()=="撤銷證明");
  Assert.Contains(options.GetProperty("actors").EnumerateArray(),a=>a.GetProperty("id").GetInt32()==actorId);

  var csv=await admin.GetStringAsync($"/api/admin/audit-logs.csv?courseId={courseId}");
  Assert.StartsWith("﻿編號,時間(台灣),操作代碼,操作",csv);Assert.Contains("撤銷證明",csv);Assert.Contains("\"'=HYPERLINK",csv);// 防 CSV 公式注入
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var export=await db.PipelineAudits.AsNoTracking().SingleAsync(a=>a.Action=="audit.export");
   Assert.Contains($"courseId={courseId}",export.Target);Assert.Equal("26 筆",export.After);Assert.NotNull(export.ActorId);
  }
 }

 [Fact]
 public async Task Reviewer_can_read_audit_logs_but_course_admin_cannot_and_legacy_actions_are_mirrored()
 {
  await using var app=new PipelineFactory();
  using var courseAdmin=await app.Admin("audit-course-admin@example.test","course_admin");
  Assert.Equal(HttpStatusCode.Forbidden,(await courseAdmin.GetAsync("/api/admin/audit-logs")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await courseAdmin.GetAsync("/api/admin/audit-logs.csv")).StatusCode);
  // 舊模組（公告）操作也寫入資料庫稽核表。
  Assert.Equal(HttpStatusCode.OK,(await courseAdmin.PostAsJsonAsync("/api/admin/announcements",new{id=0,title="稽核公告",body="內文"})).StatusCode);

  using var reviewer=await app.Admin("audit-reviewer@example.test","reviewer");
  var r=await reviewer.GetFromJsonAsync<JsonElement>("/api/admin/audit-logs?q="+Uri.EscapeDataString("公告維護"));
  var row=Assert.Single(r.GetProperty("rows").EnumerateArray());
  Assert.StartsWith("announcementId=",row.GetProperty("target").GetString());
  Assert.Equal("公告維護",row.GetProperty("actionLabel").GetString());Assert.Equal(JsonValueKind.Number,row.GetProperty("actorId").ValueKind);
  Assert.Equal(HttpStatusCode.OK,(await reviewer.GetAsync("/api/admin/audit-logs.csv")).StatusCode);
 }
}
