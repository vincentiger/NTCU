using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public sealed class CourseDirectoryTests {
 [Fact] public async Task Multi_unit_course_roundtrips_and_enforces_directory_kind_and_permission(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  async Task<int> Add(string kind,string name){var r=await c.PostAsJsonAsync("/api/pipeline/directory/"+kind,new{id=0,name});r.EnsureSuccessStatusCode();return(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();}
  var tag=await Add("tags","必修");Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/pipeline/directory/tags",new{id=tag,name="選修"})).StatusCode);Assert.Contains("選修",await c.GetStringAsync("/api/pipeline/directory/tags"));
  var a=await Add("organizations","甲單位");var b=await Add("organizations","乙單位");var t=await Add("teachers","教師甲");
  Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync("/api/pipeline/directory/organizations",new{id=0,name="甲單位"})).StatusCode);
  var created=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code="DIR01",name="測試課程",hours=1,types=4,organizer="舊單位",videoIds=Array.Empty<int>()});created.EnsureSuccessStatusCode();var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();var path=$"/api/pipeline/management/courses/{id}";
  async Task<HttpResponseMessage> Save(int revision,int[] ids)=>await c.PostAsJsonAsync(path+"/basic",new{revision,code="DIR01",name="測試課程",hours=1,types=4,organizer="舊單位",organizationIds=ids});
  Assert.Equal(HttpStatusCode.OK,(await Save(1,[a,b])).StatusCode);var data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(2,data.GetProperty("organizationIds").GetArrayLength());Assert.Equal("舊單位",data.GetProperty("course").GetProperty("legacyOrganizer").GetString());Assert.Equal("舊單位、甲單位、乙單位",data.GetProperty("course").GetProperty("organizer").GetString());
  Assert.Equal(HttpStatusCode.BadRequest,(await Save(2,[t])).StatusCode);data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(2,data.GetProperty("organizationIds").GetArrayLength());
  Assert.Equal(HttpStatusCode.OK,(await Save(2,[b])).StatusCode);data=await c.GetFromJsonAsync<JsonElement>(path);Assert.Single(data.GetProperty("organizationIds").EnumerateArray());
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/pipeline/directory/teachers",new{id=t,name="教師乙"})).StatusCode);
  using var reader=await app.Admin("reader@example.test","reviewer");Assert.Equal(HttpStatusCode.Forbidden,(await reader.PostAsJsonAsync("/api/pipeline/directory/tags",new{id=0,name="禁止"})).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await reader.PostAsJsonAsync("/api/pipeline/directory/teachers",new{id=0,name="不能新增"})).StatusCode);
 }
}
