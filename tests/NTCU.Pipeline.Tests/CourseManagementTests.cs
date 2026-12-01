using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;
public sealed class CourseManagementTests
{
 [Fact] public async Task List_delete_requires_write_access_checks_revision_and_preserves_history(){
  await using var app=new PipelineFactory();using var c=await app.Admin();var id=await Create(c,"LIST01");var path=$"/api/pipeline/management/courses/{id}";
  var list=await c.GetFromJsonAsync<JsonElement>("/api/pipeline/catalog/courses");var row=Assert.Single(list.EnumerateArray());Assert.Equal(1,row.GetProperty("revision").GetInt32());Assert.False(row.GetProperty("archived").GetBoolean());
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var course=await db.Courses.FindAsync(id);var owner=course!.OwnerId!.Value;db.Enrollments.Add(new Enrollment{CourseId=id,MemberId=owner,WatchedSeconds=120});await db.SaveChangesAsync();await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().Assign(new(owner,["reviewer"]));}
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync(path+"/delete",new{revision=1})).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync(path+"/publish",new{revision=1,published=true})).StatusCode);
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var owner=(await db.Courses.FindAsync(id))!.OwnerId!.Value;await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().Assign(new(owner,["system_admin"]));}
  Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync(path+"/delete",new{revision=0})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync(path+"/delete",new{revision=1})).StatusCode);
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var course=await db.Courses.FindAsync(id);Assert.True(course!.Archived);Assert.False(course.Published);Assert.Equal(2,course.Revision);Assert.Equal(120,(await db.Enrollments.SingleAsync(x=>x.CourseId==id)).WatchedSeconds);Assert.True(await db.PipelineAudits.AnyAsync(x=>x.Action=="course.deleted"&&x.CourseId==id));}
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync(path+"/archive",new{revision=2,archived=false})).StatusCode);
 }
 [Fact] public async Task Basic_standards_update_rule_and_reject_invalid_score(){
  await using var app=new PipelineFactory();using var c=await app.Admin();var id=await Create(c,"STD01");var path=$"/api/pipeline/management/courses/{id}";
  var result=await c.PostAsJsonAsync(path+"/basic",new{revision=1,code="STD01",name="觀看標準",types=4,hours=2,watchMinutes=90,standardScore=75});Assert.Equal(HttpStatusCode.OK,result.StatusCode);
  var data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(5400,data.GetProperty("rule").GetProperty("watchSeconds").GetInt32());Assert.Equal(75,data.GetProperty("rule").GetProperty("scoreMin").GetInt32());Assert.Equal(2,data.GetProperty("course").GetProperty("hours").GetDecimal());
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(path+"/basic",new{revision=2,code="STD01",name="觀看標準",types=4,hours=2,watchMinutes=90,standardScore=101})).StatusCode);
  data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(75,data.GetProperty("rule").GetProperty("scoreMin").GetInt32());
 }
 static async Task<int> Create(HttpClient c,string code="B02") {var r=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code,name="文化課程",types=4,hours=2,videoIds=Array.Empty<int>()});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();}
 [Fact] public async Task Workspace_persists_chapters_and_rejects_stale_edits_and_foreign_links(){
  await using var app=new PipelineFactory();using var c=await app.Admin();var id=await Create(c);var path=$"/api/pipeline/management/courses/{id}";
  var r=await c.GetAsync(path);Assert.Equal(HttpStatusCode.OK,r.StatusCode);
  var data=await r.Content.ReadFromJsonAsync<JsonElement>();var version=data.GetProperty("course").GetProperty("revision").GetInt32();
  r=await c.PostAsJsonAsync(path+"/chapters",new{revision=version,chapters=new[]{new{id=0,title="第一章",description="內容",enabled=true,videos=Array.Empty<object>()}}});Assert.Equal(HttpStatusCode.OK,r.StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync(path+"/chapters",new{revision=version,chapters=Array.Empty<object>()})).StatusCode);
  data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal("第一章",data.GetProperty("chapters")[0].GetProperty("title").GetString());
  using var other=await app.Admin("other@test.local","course_admin");Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(path)).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(path+"/publish",new{revision=version+1,published=true})).StatusCode);
 }
 [Fact] public async Task Questions_validate_pool_and_import_atomically(){
  await using var app=new PipelineFactory();using var c=await app.Admin();var id=await Create(c);var path=$"/api/pipeline/management/courses/{id}";
  var bad=await c.PostAsJsonAsync(path+"/questions",new{revision=1,id=0,type="single",prompt="題目",options=new[]{"甲","乙"},correctIndex=9,score=20,enabled=true});Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);
  var good=await c.PostAsJsonAsync(path+"/questions",new{revision=1,id=0,type="tf",prompt="是非題",options=new[]{"是","否"},correctIndex=0,score=20,enabled=true});Assert.Equal(HttpStatusCode.OK,good.StatusCode);
  var data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Single(data.GetProperty("questions").EnumerateArray());
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(path+"/import",new{revision=2,csv="type,prompt,A,B,C,D,answer,score,explanation\ntf,合法,是,否,,,A,20,\nsingle,錯誤,甲,乙,,,Z,20,"})).StatusCode);
  data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Single(data.GetProperty("questions").EnumerateArray());
 }
 [Fact] public async Task Rule_changes_have_scope_and_progress_uses_real_enrollment(){
  await using var app=new PipelineFactory();using var c=await app.Admin();var id=await Create(c);var path=$"/api/pipeline/management/courses/{id}";
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var m=new Member{Name="學員甲",Email="learner@test.local"};db.Members.Add(m);await db.SaveChangesAsync();db.Enrollments.Add(new Enrollment{CourseId=id,MemberId=m.Id,WatchedSeconds=120,BestScore=80});await db.SaveChangesAsync();}
  var r=await c.PostAsJsonAsync(path+"/rules",new{revision=1,watchMinutes=60,scoreMin=70,scorePolicy="highest",retakeLimit=0,passMode="both",sequential=false,requireSurvey=false,scope="new_only",reason="新學期規則"});Assert.Equal(HttpStatusCode.OK,r.StatusCode);
  var progress=await c.GetFromJsonAsync<JsonElement>(path+"/progress");Assert.Single(progress.EnumerateArray());Assert.DoesNotContain("學員甲",await c.GetStringAsync(path+"/progress"));
  r=await c.PostAsJsonAsync(path+"/rules",new{revision=2,watchMinutes=1,scoreMin=70,scorePolicy="highest",retakeLimit=0,passMode="both",sequential=false,requireSurvey=false,scope="all_unpassed",reason=""});Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);
 }
}
