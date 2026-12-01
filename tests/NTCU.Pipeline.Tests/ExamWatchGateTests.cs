using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
using Xunit;
public class ExamWatchGateTests{
 [Fact]public async Task Completion_is_per_enrollment_and_requires_every_assigned_video(){
 await using var app=new PipelineFactory();using var admin=await app.Admin();using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
 var a=new Member{Email="gate-a@example.test",Name="A"};var b=new Member{Email="gate-b@example.test",Name="B"};
 var c=new Course{Name="Watch gate",Code="GATE",Published=true};
 var v1=new VideoMaterial{Name="First",Code="GATE1",DurationSeconds=100,PlaybackScope="AssignedCourses"};var v2=new VideoMaterial{Name="Second",Code="GATE2",DurationSeconds=50,PlaybackScope="AssignedCourses"};
 db.AddRange(a,b,c,v1,v2);await db.SaveChangesAsync();
 var ea=new Enrollment{MemberId=a.Id,CourseId=c.Id};var eb=new Enrollment{MemberId=b.Id,CourseId=c.Id};db.AddRange(ea,eb,new CourseVideo{CourseId=c.Id,VideoId=v1.Id,AllChapters=true,Published=true},new CourseVideo{CourseId=c.Id,VideoId=v2.Id,AllChapters=true,Published=true});await db.SaveChangesAsync();
 db.VideoWatches.Add(new(){EnrollmentId=ea.Id,VideoId=v1.Id,Seconds=100});await db.SaveChangesAsync();
 Assert.False(await LearningEndpoints.WatchedAllVideos(db,c,ea));
 db.VideoWatches.Add(new(){EnrollmentId=ea.Id,VideoId=v2.Id,Seconds=50});await db.SaveChangesAsync();
 Assert.True(await LearningEndpoints.WatchedAllVideos(db,c,ea));Assert.False(await LearningEndpoints.WatchedAllVideos(db,c,eb));
 }
}
