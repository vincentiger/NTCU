using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
using Xunit;
public sealed class ManagedLearningTests {
 [Fact] public async Task Chapterless_courses_return_only_their_own_shared_video(){
  await using var app=new PipelineFactory();using var admin=await app.Admin();int a,b,va,vb;
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var m=new Member{Name="Video Learner",Email="video-test@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true};
   var ca=new Course{Name="A",Code="VIDEO-A",Published=true};var cb=new Course{Name="B",Code="VIDEO-B",Published=true};db.AddRange(m,ca,cb);await db.SaveChangesAsync();a=ca.Id;b=cb.Id;
   var v1=new VideoMaterial{Code="V-A",Name="A video",PlaybackScope="AssignedCourses"};var v2=new VideoMaterial{Code="V-B",Name="B video",PlaybackScope="AssignedCourses"};db.AddRange(v1,v2);await db.SaveChangesAsync();va=v1.Id;vb=v2.Id;
   db.AddRange(new Enrollment{MemberId=m.Id,CourseId=a},new Enrollment{MemberId=m.Id,CourseId=b},new CourseVideo{CourseId=a,VideoId=va,AllChapters=true,Published=true},new CourseVideo{CourseId=b,VideoId=vb,AllChapters=true,Published=true});await db.SaveChangesAsync();
  }
  using var client=app.CreateClient();var session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());(await client.PostAsJsonAsync("/api/login",new{email="video-test@example.test",password="Test-password-123!"})).EnsureSuccessStatusCode();
  var first=await client.GetFromJsonAsync<JsonElement>($"/api/learning/{a}/videos");var second=await client.GetFromJsonAsync<JsonElement>($"/api/learning/{b}/videos");Assert.Equal(1,first.GetArrayLength());Assert.Equal(va,first[0].GetProperty("videoId").GetInt32());Assert.Equal(vb,second[0].GetProperty("videoId").GetInt32());
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();db.Add(new CourseChapter{CourseId=a,Title="Disabled",Enabled=false});await db.SaveChangesAsync();}
  first=await client.GetFromJsonAsync<JsonElement>($"/api/learning/{a}/videos");Assert.Equal(0,first.GetArrayLength());
 }
 [Fact] public void Pass_modes_require_survey_and_use_exact_seconds(){var r=new CourseRule{WatchSeconds=60,ScoreMin=60,PassMode="both",RequireSurvey=true};Assert.False(LearningRules.Meets(r,59,100,true));Assert.False(LearningRules.Meets(r,60,100,false));Assert.True(LearningRules.Meets(r,60,60,true));r.PassMode="watch_only";Assert.True(LearningRules.Meets(r,60,-1,true));}
 [Fact] public async Task Exam_snapshot_survives_question_edits_and_rejects_resubmission(){
  await using var app=new PipelineFactory();using var admin=await app.Admin();int courseId,memberId,questionId;
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var m=new Member{Name="Learner",Email="student@example.test",PasswordHash=Passwords.Hash("Test-password-123!"),EmailVerified=true};var c=new Course{Name="Exam",Code="EXAM",Published=true,RequiredSeconds=1,DrawCount=1,ShuffleOptions=false,Hours=1};db.Add(m);db.Add(c);await db.SaveChangesAsync();courseId=c.Id;memberId=m.Id;var q=new ExamQuestion{CourseId=c.Id,Prompt="Original",OptionsJson="[\"A\",\"B\"]",CorrectIndex=0,Type="tf"};db.Add(q);db.Add(new Enrollment{MemberId=m.Id,CourseId=c.Id,WatchedSeconds=1});await db.SaveChangesAsync();questionId=q.Id;}
  using var client=app.CreateClient();var session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());(await client.PostAsJsonAsync("/api/login",new{email="student@example.test",password="Test-password-123!"})).EnsureSuccessStatusCode();session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());
  var r=await client.PostAsJsonAsync($"/api/learning/{courseId}/exam/start",new{});Assert.Equal(HttpStatusCode.OK,r.StatusCode);var paper=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.DoesNotContain("correctIndex",await r.Content.ReadAsStringAsync());
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var q=await db.ExamQuestions.FindAsync(questionId);q!.CorrectIndex=1;await db.SaveChangesAsync();}
  var body=new{paperId=paper.GetProperty("paperId").GetGuid(),answers=new Dictionary<int,int>{{questionId,0}}};r=await client.PostAsJsonAsync($"/api/learning/{courseId}/exam/submit",body);Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal(100,(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("score").GetInt32());Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync($"/api/learning/{courseId}/exam/submit",body)).StatusCode);
 }
}
