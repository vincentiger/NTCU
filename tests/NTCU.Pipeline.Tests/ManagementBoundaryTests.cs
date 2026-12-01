using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
using Xunit;
public sealed class ManagementBoundaryTests {
 static async Task<int> Create(HttpClient c,string code){var r=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code,name=code,types=4,hours=1,videoIds=Array.Empty<int>()});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();}
 static object Rule(int revision,int minutes,string scope)=>new{revision,watchMinutes=minutes,scoreMin=60,scorePolicy="highest",retakeLimit=0,passMode="both",scope,reason="驗證規則範圍"};
 [Fact] public async Task Rule_scope_preserves_existing_enrollment_and_completed_award(){
  await using var app=new PipelineFactory();using var admin=await app.Admin();var id=await Create(admin,"RULE");var path=$"/api/pipeline/management/courses/{id}";
  (await admin.PostAsJsonAsync(path+"/rules",Rule(1,10,"new_only"))).EnsureSuccessStatusCode();int eid,first;
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();first=await db.CourseRules.Where(x=>x.CourseId==id).Select(x=>x.Id).SingleAsync();var e=new Enrollment{MemberId=1,CourseId=id,RuleId=first,WatchedSeconds=120,BestScore=70};db.Add(e);await db.SaveChangesAsync();eid=e.Id;}
  (await admin.PostAsJsonAsync(path+"/rules",Rule(2,1,"new_only"))).EnsureSuccessStatusCode();
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var e=await db.Enrollments.FindAsync(eid);Assert.Equal(first,e!.RuleId);Assert.Null(e.PassedUtc);}
  (await admin.PostAsJsonAsync(path+"/rules",Rule(3,1,"all_unpassed"))).EnsureSuccessStatusCode();DateTime? passed;
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var e=await db.Enrollments.FindAsync(eid);Assert.NotEqual(first,e!.RuleId);Assert.NotNull(e.PassedUtc);Assert.Equal(1,e.AwardedHours);passed=e.PassedUtc;}
  (await admin.PostAsJsonAsync(path+"/rules",Rule(4,100,"all_unpassed"))).EnsureSuccessStatusCode();
  using(var scope=app.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var e=await db.Enrollments.FindAsync(eid);Assert.Equal(passed,e!.PassedUtc);Assert.Equal(1,e.AwardedHours);}
 }
 [Fact] public async Task Foreign_chapter_and_video_references_rejected_without_partial_writes(){
  await using var app=new PipelineFactory();using var a=await app.Admin("a@local.test","course_admin");using var b=await app.Admin("b@local.test","course_admin");var ca=await Create(a,"A");var cb=await Create(b,"B");var path=$"/api/pipeline/management/courses/{ca}";
  var vr=await b.PostAsJsonAsync("/api/pipeline/videos",new{code="FOREIGN",name="別人的影片",requireWatch=true});var vid=(await vr.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
  var r=await a.PostAsJsonAsync(path+"/chapters",new{revision=1,chapters=new[]{new{id=0,title="非法關聯",description="",enabled=true,videos=new[]{new{videoId=vid,published=true,subtitle=""}}}}});Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);
  var d=await a.GetFromJsonAsync<JsonElement>(path);Assert.Empty(d.GetProperty("chapters").EnumerateArray());Assert.Equal(1,d.GetProperty("course").GetProperty("revision").GetInt32());
  Assert.Equal(HttpStatusCode.NotFound,(await a.GetAsync($"/api/pipeline/management/courses/{cb}/progress")).StatusCode);
 }
 [Fact] public void Csv_handles_quoted_newlines_and_neutralizes_formulas(){var rows=CourseCsv.Parse("type,prompt\nsingle,\"甲,乙\n丙\"\n");Assert.Equal("甲,乙\n丙",rows[1][1]);Assert.Contains("'=SUM",CourseCsv.Write(new[]{new[]{"=SUM(A1)"}}));Assert.Throws<ArgumentException>(()=>CourseCsv.Parse("\"unterminated"));}
}
