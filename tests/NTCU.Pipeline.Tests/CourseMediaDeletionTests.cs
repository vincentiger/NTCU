using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;
public sealed class CourseMediaDeletionTests {
 [Fact] public async Task Delete_removes_private_media_keeps_other_course_media_and_cancels_processing(){
  await using var app=new PipelineFactory();using var admin=await app.Admin();int courseId,otherId,privateId,sharedId,processingId;Guid readyJob,sharedJob,processingJob;string source,output,sharedSource,processingSource,uploadPart;
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var storage=scope.ServiceProvider.GetRequiredService<MediaStorage>();var owner=await db.Members.SingleAsync(x=>x.Email=="admin@example.test");
   var course=new Course{OwnerId=owner.Id,Code="DEL1",Name="刪除課程",Types=4,Hours=1};var other=new Course{OwnerId=owner.Id,Code="KEEP1",Name="保留課程",Types=4,Hours=1};db.AddRange(course,other);await db.SaveChangesAsync();courseId=course.Id;otherId=other.Id;
   var own=new VideoMaterial{OwnerId=owner.Id,Code="PRIVATE",Name="獨用"};var shared=new VideoMaterial{OwnerId=owner.Id,Code="SHARED",Name="共用"};var processing=new VideoMaterial{OwnerId=owner.Id,Code="PROCESSING",Name="處理中"};db.AddRange(own,shared,processing);await db.SaveChangesAsync();privateId=own.Id;sharedId=shared.Id;processingId=processing.Id;
   db.CourseVideos.AddRange(new(){CourseId=courseId,VideoId=own.Id},new(){CourseId=courseId,VideoId=shared.Id},new(){CourseId=courseId,VideoId=processing.Id},new(){CourseId=other.Id,VideoId=shared.Id});
   var chapter=new CourseChapter{CourseId=courseId,Title="刪除章節"};var keepChapter=new CourseChapter{CourseId=otherId,Title="保留章節"};db.AddRange(chapter,keepChapter);await db.SaveChangesAsync();
   (await db.CourseVideos.SingleAsync(x=>x.CourseId==courseId&&x.VideoId==privateId)).ChapterId=chapter.Id;
   db.Add(new CourseVideoChapter{CourseId=courseId,VideoId=sharedId,ChapterId=chapter.Id});await db.SaveChangesAsync();
   var job=new MediaJob{VideoId=own.Id,State="Ready",OutputVersion=Guid.NewGuid().ToString("N")};var keep=new MediaJob{VideoId=shared.Id,State="Ready"};var running=new MediaJob{VideoId=processing.Id,State="Processing",LeaseToken=Guid.NewGuid().ToString("N"),LeaseUntilUtc=DateTime.UtcNow.AddMinutes(2)};db.AddRange(job,keep,running);own.ActiveMediaId=job.Id;shared.ActiveMediaId=keep.Id;processing.ActiveMediaId=running.Id;await db.SaveChangesAsync();readyJob=job.Id;sharedJob=keep.Id;processingJob=running.Id;
   source=storage.Source(job.Id);output=storage.Output(job.Id,job.OutputVersion);sharedSource=storage.Source(keep.Id);processingSource=storage.Source(running.Id);Directory.CreateDirectory(Path.GetDirectoryName(source)!);Directory.CreateDirectory(output);await File.WriteAllTextAsync(source,"private");await File.WriteAllTextAsync(Path.Combine(output,"master.m3u8"),"private HLS");await File.WriteAllTextAsync(sharedSource,"shared");await File.WriteAllTextAsync(processingSource,"processing");
   var uploadDir=Path.Combine(storage.Root,"uploads",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(uploadDir);await File.WriteAllTextAsync(Path.Combine(uploadDir,"session.json"),JsonSerializer.Serialize(new{VideoId=privateId}));uploadPart=Path.Combine(uploadDir,"0.part");await File.WriteAllTextAsync(uploadPart,"pending");
   db.Enrollments.Add(new(){CourseId=courseId,MemberId=owner.Id,WatchedSeconds=120});await db.SaveChangesAsync();
  }
  using var outsider=await app.Admin("delete-other@test.local","course_admin");Assert.Equal(HttpStatusCode.NotFound,(await outsider.PostAsJsonAsync($"/api/pipeline/management/courses/{courseId}/delete",new{revision=1})).StatusCode);Assert.True(File.Exists(source));
  (await admin.PostAsJsonAsync($"/api/pipeline/management/courses/{courseId}/delete",new{revision=1})).EnsureSuccessStatusCode();
  Assert.False(File.Exists(source));Assert.False(Directory.Exists(output));Assert.False(File.Exists(uploadPart));Assert.True(File.Exists(sharedSource));Assert.True(File.Exists(processingSource));
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();Assert.False(await db.CourseChapters.AnyAsync(x=>x.CourseId==courseId));Assert.True(await db.CourseChapters.AnyAsync(x=>x.CourseId==otherId));Assert.False(await db.Set<CourseVideoChapter>().AnyAsync(x=>x.CourseId==courseId));Assert.Contains("刪除章節",System.Text.Json.JsonSerializer.Deserialize<JsonElement>((await db.PipelineAudits.SingleAsync(x=>x.CourseId==courseId&&x.Action=="course.deleted")).Before).GetProperty("chapters")[0].GetProperty("title").GetString());Assert.False(await db.VideoMaterials.AnyAsync(x=>x.Id==privateId||x.Id==processingId));Assert.True(await db.VideoMaterials.AnyAsync(x=>x.Id==sharedId));Assert.False(await db.CourseVideos.AnyAsync(x=>x.CourseId==courseId));Assert.True(await db.CourseVideos.AnyAsync(x=>x.CourseId==otherId&&x.VideoId==sharedId));Assert.Equal(120,(await db.Enrollments.SingleAsync(x=>x.CourseId==courseId)).WatchedSeconds);Assert.Equal("Deleted",(await db.MediaJobs.FindAsync(readyJob))!.State);Assert.Equal("Ready",(await db.MediaJobs.FindAsync(sharedJob))!.State);
   var running=await db.MediaJobs.FindAsync(processingJob);Assert.Equal("DeletePending",running!.State);Assert.False(await new MediaQueue(db).RenewAsync(running));Assert.False(await new MediaQueue(db).FinishAsync(running,100,null));
   await db.MediaJobs.Where(x=>x.Id==processingJob).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtc,DateTime.UtcNow.AddSeconds(-1)));await MediaCleanup.Sweep(db,scope.ServiceProvider.GetRequiredService<MediaStorage>());Assert.False(File.Exists(processingSource));
  }
  var list=await admin.GetFromJsonAsync<JsonElement>("/api/pipeline/videos");Assert.DoesNotContain(list.EnumerateArray(),v=>v.GetProperty("id").GetInt32()==privateId);
 }
}
