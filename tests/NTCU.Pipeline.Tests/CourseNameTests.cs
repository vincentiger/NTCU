using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public sealed class CourseNameTests {
 [Fact] public async Task Save_checks_existing_names_and_excludes_current_course(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  async Task<HttpResponseMessage> Create(string code,string name)=>await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code,name,types=4,hours=1,videoIds=Array.Empty<int>()});
  var first=await Create("NAME01","文化教育");first.EnsureSuccessStatusCode();var id=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
  var duplicate=await Create("NAME02"," 文化教育 ");Assert.Equal(HttpStatusCode.Conflict,duplicate.StatusCode);Assert.Contains("課程名稱已存在",await duplicate.Content.ReadAsStringAsync());
  var second=await Create("NAME03","其他課程");second.EnsureSuccessStatusCode();var secondId=(await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync($"/api/pipeline/management/courses/{id}/basic",new{revision=1,code="NAME01",name="文化教育",types=4,hours=1})).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync($"/api/pipeline/management/courses/{secondId}/basic",new{revision=1,code="NAME03",name="文化教育",types=4,hours=1})).StatusCode);
  var unchanged=await c.GetFromJsonAsync<JsonElement>($"/api/pipeline/management/courses/{secondId}");Assert.Equal("其他課程",unchanged.GetProperty("course").GetProperty("name").GetString());
 }

 [Fact] public async Task Deleted_course_name_can_be_reused_but_restore_cannot_duplicate_active_name(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  async Task<int> Create(string code,string name){var r=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code,name,types=4,hours=1,videoIds=Array.Empty<int>()});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();}
  var oldId=await Create("REUSE01","Reuse Course");
  (await c.PostAsJsonAsync($"/api/pipeline/management/courses/{oldId}/delete",new{revision=1})).EnsureSuccessStatusCode();
  var newId=await Create("REUSE02"," reuse course ");Assert.NotEqual(oldId,newId);
  var restored=await c.PostAsJsonAsync($"/api/pipeline/management/courses/{oldId}/archive",new{revision=2,archived=false});Assert.Equal(HttpStatusCode.Conflict,restored.StatusCode);
  var old=await c.GetFromJsonAsync<JsonElement>($"/api/pipeline/management/courses/{oldId}");Assert.True(old.GetProperty("course").GetProperty("archived").GetBoolean());
  (await c.PostAsJsonAsync($"/api/pipeline/management/courses/{newId}/delete",new{revision=1})).EnsureSuccessStatusCode();
  (await c.PostAsJsonAsync($"/api/pipeline/management/courses/{oldId}/archive",new{revision=2,archived=false})).EnsureSuccessStatusCode();
 }

 [Fact] public async Task Deleted_codes_restart_at_001_and_restore_checks_code_conflict(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  async Task<int> Create(string name){var r=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{autoCode=true,categoryCode="00",subcategoryCode="X",name,types=4,hours=1,videoIds=Array.Empty<int>()});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();}
  async Task<string?> Next()=> (await c.GetFromJsonAsync<JsonElement>("/api/pipeline/course-code?categoryCode=00&subcategoryCode=X")).GetProperty("code").GetString();
  Assert.Equal("NTCU_00_X_001",await Next());var oldId=await Create("Old course");Assert.Equal("NTCU_00_X_002",await Next());
  (await c.PostAsJsonAsync($"/api/pipeline/management/courses/{oldId}/delete",new{revision=1})).EnsureSuccessStatusCode();
  Assert.Equal("NTCU_00_X_001",await Next());var newId=await Create("New course");Assert.NotEqual(oldId,newId);var workspace=await c.GetFromJsonAsync<JsonElement>($"/api/pipeline/management/courses/{newId}");Assert.Equal(0,workspace.GetProperty("chapters").GetArrayLength());Assert.Equal("NTCU_00_X_002",await Next());
  Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync($"/api/pipeline/management/courses/{oldId}/archive",new{revision=2,archived=false})).StatusCode);
 }
}
