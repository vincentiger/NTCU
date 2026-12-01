using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class CourseReminderTests
{
 [Fact] public async Task Due_reminders_are_unique_respect_preferences_and_do_not_claim_unconfigured_mail_sent(){
  await using var app=new PipelineFactory();using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
  var now=DateTime.UtcNow;var m=new Member{Name="Reminder",Email="reminder@example.test",EmailVerified=true};
  var course=new Course{Name="Future",Published=true,StartsAt=now.AddHours(8+24).AddMinutes(-1)};
  db.AddRange(m,course);await db.SaveChangesAsync();db.Add(new Enrollment{MemberId=m.Id,CourseId=course.Id});
  db.Add(new CourseReminderPreference{MemberId=m.Id,CourseId=course.Id,DayBefore=true,ThreeHoursBefore=true,Email=true,InApp=true,UpdatedUtc=now.AddDays(-2)});await db.SaveChangesAsync();
  var unselected=new Course{Name="Not selected for reminder",Published=true,StartsAt=course.StartsAt};db.Add(unselected);await db.SaveChangesAsync();db.Add(new Enrollment{MemberId=m.Id,CourseId=unselected.Id});await db.SaveChangesAsync();
  await CourseReminders.GenerateAsync(db,now);await CourseReminders.GenerateAsync(db,now);
  var n=Assert.Single(await db.CourseReminderNotices.ToListAsync());Assert.Equal(24,n.HoursBefore);Assert.True(n.InApp);Assert.True(n.EmailRequested);
  var mail=scope.ServiceProvider.GetRequiredService<MailService>();Assert.False(mail.IsConfigured);await CourseReminders.SendEmailsAsync(db,mail,now);Assert.Null(n.EmailSentUtc);
  await CourseReminders.GenerateAsync(db,now.AddHours(21));Assert.Equal(2,await db.CourseReminderNotices.CountAsync());
  course.Archived=true;course.StartsAt=now.AddDays(1).AddHours(8);await db.SaveChangesAsync();await CourseReminders.GenerateAsync(db,now);Assert.Equal(2,await db.CourseReminderNotices.CountAsync());
 }
 [Fact] public async Task Reminder_api_requires_login_and_cannot_read_another_users_notice(){
  await using var app=new PipelineFactory();using var client=app.CreateClient();Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/reminders")).StatusCode);
  int own,other,notice,courseId;using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var a=new Member{Name="Own",Email="own@example.test",EmailVerified=true,PasswordHash=Passwords.Hash("Test-password-123!")};var b=new Member{Name="Other",Email="other@example.test"};db.AddRange(a,b);await db.SaveChangesAsync();own=a.Id;other=b.Id;var course=new Course{Name="Selected",Published=true,StartsAt=DateTime.UtcNow.AddDays(2)};db.Add(course);await db.SaveChangesAsync();courseId=course.Id;db.Add(new Enrollment{MemberId=own,CourseId=courseId});await db.SaveChangesAsync();var n=new CourseReminderNotice{MemberId=other,CourseId=999,InApp=true};db.Add(n);await db.SaveChangesAsync();notice=n.Id;}
  var session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());
  (await client.PostAsJsonAsync("/api/login",new{email="own@example.test",password="Test-password-123!"})).EnsureSuccessStatusCode();
  session=await client.GetFromJsonAsync<JsonElement>("/api/session");client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());
  Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/reminders",new{dayBefore=true,threeHoursBefore=true,email=true,inApp=true})).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/reminders",new{courseId=999,dayBefore=true,threeHoursBefore=true,email=true,inApp=true})).StatusCode);
  (await client.PostAsJsonAsync("/api/reminders",new{courseId,dayBefore=true,threeHoursBefore=true,email=true,inApp=true})).EnsureSuccessStatusCode();
  Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync($"/api/reminders/{notice}/read",new{})).StatusCode);
  var result=await client.GetFromJsonAsync<JsonElement>($"/api/reminders?courseId={courseId}");Assert.Empty(result.GetProperty("notices").EnumerateArray());Assert.True(result.GetProperty("preferences").GetProperty("dayBefore").GetBoolean());
  using var check=app.Services.CreateScope();var prefs=await check.ServiceProvider.GetRequiredService<TrainingDb>().CourseReminderPreferences.SingleAsync();Assert.Equal(own,prefs.MemberId);
 }
}
