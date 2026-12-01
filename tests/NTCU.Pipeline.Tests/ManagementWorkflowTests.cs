using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.IO.Compression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
using Xunit;
public sealed class ManagementWorkflowTests {
 [Fact] public async Task Course_chapter_question_rules_publish_archive_and_odf_are_persistent(){
  await using var app=new PipelineFactory();using var admin=await app.Admin();
  var r=await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code="WORKFLOW",name="完整流程課程",types=4,hours=2.5,videoIds=Array.Empty<int>()});r.EnsureSuccessStatusCode();int id=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();string p=$"/api/pipeline/management/courses/{id}";
  r=await admin.PostAsJsonAsync("/api/pipeline/videos",new{code="EXTERNAL",name="外部教材",requireWatch=true,externalUrl="https://example.test/material.mp4",externalDurationSeconds=600});r.EnsureSuccessStatusCode();int vid=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
  r=await admin.PostAsJsonAsync(p+"/chapters",new{revision=1,chapters=new[]{new{id=0,title="第一章",description="文化",enabled=true,videos=new[]{new{videoId=vid,published=true,subtitle=""}}}}});r.EnsureSuccessStatusCode();
  r=await admin.PostAsJsonAsync(p+"/rules",new{revision=2,watchMinutes=1,scoreMin=60,passMode="both",scorePolicy="highest",scope="new_only",reason="初始規則"});r.EnsureSuccessStatusCode();
  r=await admin.PostAsJsonAsync(p+"/import",new{revision=3,csv="type,prompt,A,B,C,D,answer,score,explanation\ntf,文化尊重,是,否,,,A,20,應尊重"});r.EnsureSuccessStatusCode();
  r=await admin.PostAsJsonAsync(p+"/exam-settings",new{revision=4,drawCount=1,durationMinutes=10,shuffleOptions=true,shuffleQuestions=true});r.EnsureSuccessStatusCode();
  r=await admin.PostAsJsonAsync(p+"/publish",new{revision=5,published=true});r.EnsureSuccessStatusCode();
  var d=await admin.GetFromJsonAsync<JsonElement>(p);Assert.True(d.GetProperty("course").GetProperty("published").GetBoolean());Assert.Equal(6,d.GetProperty("course").GetProperty("revision").GetInt32());Assert.Single(d.GetProperty("questions").EnumerateArray());Assert.Equal(vid,d.GetProperty("chapters")[0].GetProperty("videos")[0].GetProperty("videoId").GetInt32());
  using(var bytes=new MemoryStream()){using(var zip=new ZipArchive(bytes,ZipArchiveMode.Create,true)){using var w=new StreamWriter(zip.CreateEntry("mimetype").Open());w.Write("application/vnd.oasis.opendocument.text");}using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(bytes.ToArray()),"file","講義.odt");r=await admin.PostAsync($"/api/pipeline/catalog/courses/{id}/files/material",form);r.EnsureSuccessStatusCode();}
  var csv=await admin.GetStringAsync(p+"/questions.csv");Assert.Contains("文化尊重",csv);
  r=await admin.PostAsJsonAsync(p+"/archive",new{revision=6,archived=true});r.EnsureSuccessStatusCode();d=await admin.GetFromJsonAsync<JsonElement>(p);Assert.True(d.GetProperty("course").GetProperty("archived").GetBoolean());Assert.False(d.GetProperty("course").GetProperty("published").GetBoolean());
  var audit=await admin.GetFromJsonAsync<JsonElement>(p+"/audit-log");Assert.Contains(audit.EnumerateArray(),x=>x.GetProperty("action").GetString()=="course.questions.import");
  using var publicClient=app.CreateClient();Assert.DoesNotContain("完整流程課程",await publicClient.GetStringAsync("/api/courses"));
 }
 [Fact] public async Task Legacy_question_and_learning_endpoints_do_not_expose_managed_data(){
  await using var app=new PipelineFactory();using var a=await app.Admin("owner@test.local","course_admin");using var b=await app.Admin("other@test.local","course_admin");
  var r=await a.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code="PRIVATE",name="Private",types=4,hours=1,videoIds=Array.Empty<int>()});int cid=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
  r=await a.PostAsJsonAsync($"/api/pipeline/management/courses/{cid}/questions",new{revision=1,type="tf",prompt="Private answer",options=new[]{"Yes","No"},correctIndex=0,score=20});r.EnsureSuccessStatusCode();
  Assert.DoesNotContain("Private answer",await b.GetStringAsync("/api/admin/questions"));
  r=await b.PostAsJsonAsync("/api/admin/questions",new{id=0,courseId=cid,order=2,prompt="Bypass",options=new[]{"A","B"},correctIndex=0});Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var member=new Member{Name="Private student",Email="private@test.local"};db.Add(member);await db.SaveChangesAsync();db.Enrollments.Add(new(){CourseId=cid,MemberId=member.Id});await db.SaveChangesAsync();}
  Assert.DoesNotContain("Private student",await b.GetStringAsync("/api/admin/learning"));
 }
}
