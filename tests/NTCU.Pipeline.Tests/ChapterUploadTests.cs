using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;
public sealed class ChapterUploadTests {
 static async Task<int> Video(HttpClient c,string code){var r=await c.PostAsJsonAsync("/api/pipeline/videos",new{code,name=code,hours=0,requireWatch=true,playbackScope="AssignedCourses"});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();}
 [Fact] public async Task Assignment_supports_multiple_chapters_common_future_chapters_and_unique_watch_relation(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  var r=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code="MULTI",name="多章共用",types=4,hours=1,videoIds=Array.Empty<int>()});r.EnsureSuccessStatusCode();var id=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();var path=$"/api/pipeline/management/courses/{id}";
  object Ch(string title)=>new{id=0,title,description="",enabled=true,videos=Array.Empty<object>()};
  (await c.PostAsJsonAsync(path+"/chapters",new{revision=1,chapters=new[]{Ch("一"),Ch("二")}})).EnsureSuccessStatusCode();
  var workspace=await c.GetFromJsonAsync<JsonElement>(path);var ids=workspace.GetProperty("chapters").EnumerateArray().Select(x=>x.GetProperty("id").GetInt32()).ToArray();var video=await Video(c,"V-MULTI");
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(path+"/video-assignment",new{revision=2,videoId=video,allChapters=false,chapterIds=new[]{99999}})).StatusCode);
  (await c.PostAsJsonAsync(path+"/video-assignment",new{revision=2,videoId=video,allChapters=false,chapterIds=ids})).EnsureSuccessStatusCode();
  workspace=await c.GetFromJsonAsync<JsonElement>(path);Assert.All(workspace.GetProperty("chapters").EnumerateArray(),ch=>Assert.Single(ch.GetProperty("videos").EnumerateArray()));
  // Save the full chapter editor payload without creating duplicate course-video rows.
  (await c.PostAsJsonAsync(path+"/chapters",new{revision=3,chapters=workspace.GetProperty("chapters")})).EnsureSuccessStatusCode();
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();Assert.Equal(1,await db.CourseVideos.CountAsync(x=>x.CourseId==id));Assert.Equal(2,await db.Set<CourseVideoChapter>().CountAsync(x=>x.CourseId==id));}
  (await c.PostAsJsonAsync(path+"/video-assignment",new{revision=4,videoId=video,allChapters=true,chapterIds=Array.Empty<int>()})).EnsureSuccessStatusCode();
  workspace=await c.GetFromJsonAsync<JsonElement>(path);var rows=workspace.GetProperty("chapters").EnumerateArray().Select(x=>(object)x.Clone()).Append(Ch("三")).ToArray();
  (await c.PostAsJsonAsync(path+"/chapters",new{revision=5,chapters=rows})).EnsureSuccessStatusCode();
  workspace=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(3,workspace.GetProperty("chapters").GetArrayLength());Assert.All(workspace.GetProperty("chapters").EnumerateArray(),ch=>Assert.Single(ch.GetProperty("videos").EnumerateArray()));
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var course=await db.Courses.FindAsync(id);course!.Published=true;var v=await db.VideoMaterials.FindAsync(video);v!.ExternalUrl="https://example.test/video.mp4";v.DurationSeconds=120;db.Enrollments.Add(new(){CourseId=id,MemberId=course.OwnerId!.Value});await db.SaveChangesAsync();}
  using(var learner=app.CreateClient()){var session=await learner.GetFromJsonAsync<JsonElement>("/api/session");learner.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());(await learner.PostAsJsonAsync("/api/login",new{email="admin@example.test",password="Test-password-123!"})).EnsureSuccessStatusCode();session=await learner.GetFromJsonAsync<JsonElement>("/api/session");learner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");learner.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());
   var available=await learner.GetFromJsonAsync<JsonElement>($"/api/learning/{id}/videos");Assert.Single(available.EnumerateArray());for(int i=0;i<2;i++)(await learner.PostAsJsonAsync($"/api/learning/{id}/videos/{video}/start",new{})).EnsureSuccessStatusCode();
   using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();Assert.Equal(1,await db.VideoWatches.CountAsync(x=>x.VideoId==video));
  }
  using var other=await app.Admin("other-upload@test.local","course_admin");Assert.Equal(HttpStatusCode.NotFound,(await other.PostAsJsonAsync(path+"/video-assignment",new{revision=6,videoId=video,allChapters=true,chapterIds=Array.Empty<int>()})).StatusCode);
 }
 [Theory][InlineData(false)][InlineData(true)] public async Task Chunks_resume_validate_hash_and_finalize_once_with_permissions(bool transportStream){
  await using var app=new PipelineFactory();using var c=await app.Admin();var video=await Video(c,"CHUNK");var root=$"/api/pipeline/videos/{video}/uploads";
  var bytes=new byte[ChunkUploadEndpoints.ChunkSize+16];bytes[0]=0;bytes[3]=24;System.Text.Encoding.ASCII.GetBytes("ftyp").CopyTo(bytes,4);
  if(transportStream){Array.Clear(bytes);for(int i=0;i<5;i++){bytes[i*188]=0x47;bytes[i*188+3]=0x10;}}
  var r=await c.PostAsJsonAsync(root,new{name="sample.mp4",size=bytes.Length});r.EnsureSuccessStatusCode();var token=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("uploadId").GetGuid();var path=root+"/"+token;
  async Task<HttpResponseMessage> Part(int n,bool valid=true){var data=bytes.Skip(n*ChunkUploadEndpoints.ChunkSize).Take(ChunkUploadEndpoints.ChunkSize).ToArray();using var body=new ByteArrayContent(data);body.Headers.Add("X-Chunk-SHA256",valid?Convert.ToHexString(SHA256.HashData(data)):new string('0',64));return await c.PostAsync(path+"/chunks/"+n,body);}
  Assert.Equal(HttpStatusCode.Conflict,(await Part(1)).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Part(0,false)).StatusCode);
  (await Part(0)).EnsureSuccessStatusCode();(await Part(0)).EnsureSuccessStatusCode();
  var status=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(1,status.GetProperty("received").GetInt32());Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(path+"/complete",new{})).StatusCode);
  using var other=await app.Admin("second-upload@test.local","system_admin");Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(path)).StatusCode);
  (await Part(1)).EnsureSuccessStatusCode();(await c.PostAsJsonAsync(path+"/complete",new{})).EnsureSuccessStatusCode();(await c.PostAsJsonAsync(path+"/complete",new{})).EnsureSuccessStatusCode();
  using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var job=await db.MediaJobs.SingleAsync(x=>x.VideoId==video);Assert.Equal(token,job.Id);Assert.Equal("CHUNK.mp4",job.OriginalName);Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)),job.Sha256);Assert.Equal(bytes.Length,job.Size);Assert.Equal("Queued",job.State);
 }

 [Fact] public async Task Upload_waits_for_transient_session_lock_without_losing_session(){
  await using var app=new PipelineFactory();using var c=await app.Admin();var video=await Video(c,"LOCK");var root=$"/api/pipeline/videos/{video}/uploads";
  var started=await c.PostAsJsonAsync(root,new{name="lock.mp4",size=100});started.EnsureSuccessStatusCode();var token=(await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("uploadId").GetGuid();
  using var scope=app.Services.CreateScope();var storage=scope.ServiceProvider.GetRequiredService<MediaStorage>();
  var gate=new FileStream(Path.Combine(storage.Root,"uploads",token.ToString("N"),"lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
  Task<HttpResponseMessage> response;
  try{response=c.GetAsync(root+"/"+token);await Task.Delay(300);Assert.False(response.IsCompleted);}finally{gate.Dispose();}
  var result=await response;result.EnsureSuccessStatusCode();Assert.Equal(0,(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("received").GetInt32());
 }
}
