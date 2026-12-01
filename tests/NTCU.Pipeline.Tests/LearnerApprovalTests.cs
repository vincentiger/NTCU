using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class LearnerApprovalTests
{
 static async Task<HttpClient> Learner(PipelineFactory app)
 {
  var c=app.CreateClient();var s=await c.GetFromJsonAsync<JsonElement>("/api/session");
  c.DefaultRequestHeaders.Add("X-CSRF-TOKEN",s.GetProperty("csrf").GetString());return c;
 }
 static Task<HttpResponseMessage> Login(HttpClient c)=>c.PostAsJsonAsync("/api/login",new{email="pending@example.test",password="Test-password-123!"});

 [Fact]
 public async Task Pending_learner_needs_approval_and_suspension_ends_existing_session()
 {
  await using var app=new PipelineFactory();int id;
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var m=new Member{Name="待核可",Email="pending@example.test",EmailVerified=true,PasswordHash=Passwords.Hash("Test-password-123!"),LearnerStatus=LearnerStatuses.Pending};
   db.Members.Add(m);await db.SaveChangesAsync();id=m.Id;
  }
  using var learner=await Learner(app);
  var denied=await Login(learner);
  Assert.Equal(HttpStatusCode.BadRequest,denied.StatusCode);
  Assert.Contains("核可",await denied.Content.ReadAsStringAsync());

  using var admin=await app.Admin();
  var list=await admin.GetFromJsonAsync<JsonElement>("/api/admin/learner-registrations");
  Assert.Contains(list.EnumerateArray(),x=>x.GetProperty("id").GetInt32()==id&&x.GetProperty("status").GetString()=="Pending");
  (await admin.PostAsJsonAsync("/api/admin/learner-review",new{memberId=id,approve=true,reason=""})).EnsureSuccessStatusCode();

  (await Login(learner)).EnsureSuccessStatusCode();
  Assert.Equal(HttpStatusCode.OK,(await learner.GetAsync("/api/me")).StatusCode);

  var missing=await admin.PostAsJsonAsync("/api/admin/learner-status",new{memberId=id,suspend=true,reasonCode="other",note=""});
  Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);
  (await admin.PostAsJsonAsync("/api/admin/learner-status",new{memberId=id,suspend=true,reasonCode="violation",note="多次分享帳號"})).EnsureSuccessStatusCode();

  Assert.Equal(HttpStatusCode.Unauthorized,(await learner.GetAsync("/api/me")).StatusCode);
  var suspended=await Login(learner);
  Assert.Equal(HttpStatusCode.BadRequest,suspended.StatusCode);
  Assert.Contains("違反平台使用規範：多次分享帳號",await suspended.Content.ReadAsStringAsync());

  var members=await admin.GetFromJsonAsync<JsonElement>("/api/admin/members");
  Assert.Contains(members.EnumerateArray(),x=>x.GetProperty("id").GetInt32()==id&&x.GetProperty("learnerStatus").GetString()=="Suspended");

  (await admin.PostAsJsonAsync("/api/admin/learner-status",new{memberId=id,suspend=false,note="已確認"})).EnsureSuccessStatusCode();
  (await Login(learner)).EnsureSuccessStatusCode();
 }

 [Fact]
 public async Task Roles_without_members_manage_cannot_review_or_suspend()
 {
  await using var app=new PipelineFactory();
  using var reviewer=await app.Admin("reviewer@example.test","reviewer");
  Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.GetAsync("/api/admin/learner-registrations")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/learner-status",new{memberId=1,suspend=true,reasonCode="violation"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await reviewer.GetAsync("/api/admin/members")).StatusCode);
 }
}
