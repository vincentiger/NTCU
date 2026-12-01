using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;
public class EnrollmentCancellationTests
{
 [Theory][InlineData("none",true)][InlineData("watch",false)][InlineData("exam",false)][InlineData("score",false)][InlineData("adjusted",false)][InlineData("passed",false)]
 public async Task Eligibility_matches_cancel_and_preserves_started_records(string activity,bool allowed){
  await using var app=new PipelineFactory();using var client=app.CreateClient();int courseId,memberId;
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var m=new Member{Name="Cancel",Email="cancel@example.test",EmailVerified=true,PasswordHash=Passwords.Hash("Test-password-123!")};var c=new Course{Name="Cancellation test",Published=true,RequiredSeconds=3600};db.AddRange(m,c);await db.SaveChangesAsync();memberId=m.Id;courseId=c.Id;var e=new Enrollment{MemberId=m.Id,CourseId=c.Id};if(activity=="watch")e.WatchedSeconds=1;if(activity=="score")e.BestScore=0;if(activity=="adjusted")e.AdjustedSeconds=-1;if(activity=="passed")e.PassedUtc=DateTime.UtcNow;db.Add(e);if(activity=="exam")db.Add(new ExamAttempt{MemberId=m.Id,CourseId=c.Id,Score=0});db.Add(new CourseReminderPreference{MemberId=m.Id,CourseId=c.Id,InApp=true});await db.SaveChangesAsync();}
  var session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());(await client.PostAsJsonAsync("/api/login",new{email="cancel@example.test",password="Test-password-123!"})).EnsureSuccessStatusCode();session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());
  var rows=await client.GetFromJsonAsync<JsonElement>("/api/my-courses");Assert.Equal(allowed,rows.EnumerateArray().Single().GetProperty("canCancel").GetBoolean());
  var response=await client.PostAsJsonAsync($"/api/courses/{courseId}/cancel",new{});Assert.Equal(allowed?HttpStatusCode.OK:HttpStatusCode.BadRequest,response.StatusCode);
  using var verify=app.Services.CreateScope();var check=verify.ServiceProvider.GetRequiredService<TrainingDb>();Assert.Equal(!allowed,await check.Enrollments.AnyAsync(e=>e.MemberId==memberId&&e.CourseId==courseId));Assert.Equal(!allowed,await check.CourseReminderPreferences.AnyAsync(e=>e.MemberId==memberId&&e.CourseId==courseId));Assert.True(await check.Courses.AnyAsync(c=>c.Id==courseId));
 }
}
