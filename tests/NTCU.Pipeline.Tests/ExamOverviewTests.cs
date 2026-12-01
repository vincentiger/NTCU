using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class ExamOverviewTests
{
 [Fact]
 public async Task Overview_reports_bank_draw_rules_and_stats_and_exam_draws_only_enabled_questions()
 {
  await using var app=new PipelineFactory();int courseId;var enabledIds=new HashSet<int>();
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   var owner=new Member{Name="Owner",Email="owner@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true};
   var student=new Member{Name="Learner",Email="exam-learner@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true};
   var other=new Member{Name="Other",Email="exam-other@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true};
   db.AddRange(owner,student,other);await db.SaveChangesAsync();
   var c=new Course{Name="題庫課程",Code="EXAM-BANK",Published=true,RequiredSeconds=1,Hours=1,DrawCount=3,ExamMinutes=20,OwnerId=owner.Id};db.Add(c);await db.SaveChangesAsync();courseId=c.Id;
   var questions=Enumerable.Range(1,6).Select(i=>new ExamQuestion{CourseId=c.Id,Prompt="題目"+i,OptionsJson="[\"是\",\"否\"]",CorrectIndex=0,Type="tf",Enabled=i<=5,Order=i}).ToList();
   db.AddRange(questions);db.Add(new CourseRule{CourseId=c.Id,Version=1,WatchSeconds=1,ScoreMin=60,RetakeLimit=3,PassMode="both"});
   db.Add(new Enrollment{MemberId=student.Id,CourseId=c.Id,WatchedSeconds=1});
   db.AddRange(new ExamAttempt{MemberId=student.Id,CourseId=c.Id,Score=80},new ExamAttempt{MemberId=other.Id,CourseId=c.Id,Score=40});
   await db.SaveChangesAsync();foreach(var q in questions.Where(q=>q.Enabled))enabledIds.Add(q.Id);
  }
  using var admin=await app.Admin();
  var overview=await admin.GetFromJsonAsync<JsonElement>("/api/pipeline/exam-overview");
  var row=overview.EnumerateArray().Single(x=>x.GetProperty("id").GetInt32()==courseId);
  Assert.Equal(6,row.GetProperty("total").GetInt32());Assert.Equal(5,row.GetProperty("enabled").GetInt32());
  Assert.Equal(3,row.GetProperty("drawCount").GetInt32());Assert.Equal(20,row.GetProperty("examMinutes").GetInt32());
  Assert.Equal(60,row.GetProperty("rule").GetProperty("scoreMin").GetInt32());Assert.Equal(3,row.GetProperty("rule").GetProperty("retakeLimit").GetInt32());
  Assert.Equal(2,row.GetProperty("attempts").GetInt32());Assert.Equal(2,row.GetProperty("examinees").GetInt32());
  Assert.Equal(60,row.GetProperty("average").GetDouble());Assert.Equal(50,row.GetProperty("passRate").GetDouble());

  using var learner=app.CreateClient();var s=await learner.GetFromJsonAsync<JsonElement>("/api/session");learner.DefaultRequestHeaders.Add("X-CSRF-TOKEN",s.GetProperty("csrf").GetString());
  (await learner.PostAsJsonAsync("/api/login",new{email="exam-learner@example.test",password="Test-password-123!"})).EnsureSuccessStatusCode();
  s=await learner.GetFromJsonAsync<JsonElement>("/api/session");learner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");learner.DefaultRequestHeaders.Add("X-CSRF-TOKEN",s.GetProperty("csrf").GetString());
  var r=await learner.PostAsJsonAsync($"/api/learning/{courseId}/exam/start",new{});Assert.Equal(HttpStatusCode.OK,r.StatusCode);
  var paper=await r.Content.ReadFromJsonAsync<JsonElement>();var drawn=paper.GetProperty("questions").EnumerateArray().Select(q=>q.GetProperty("id").GetInt32()).ToList();
  Assert.Equal(3,drawn.Count);Assert.Equal(3,drawn.Distinct().Count());Assert.All(drawn,x=>Assert.Contains(x,enabledIds));
 }

 [Fact]
 public async Task Overview_requires_question_permission()
 {
  await using var app=new PipelineFactory();
  using var reviewer=await app.Admin("reviewer@example.test","reviewer");
  var r=await reviewer.GetAsync("/api/pipeline/exam-overview");
  Assert.Contains(r.StatusCode,new[]{HttpStatusCode.Forbidden});
 }
}
