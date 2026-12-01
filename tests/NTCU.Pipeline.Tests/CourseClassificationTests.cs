using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public sealed class CourseClassificationTests
{
 [Fact] public async Task Categories_generate_sequential_codes_and_reject_foreign_subcategory(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  var r=await c.PostAsJsonAsync("/api/pipeline/classifications",new{parentCode="",name="文化"});Assert.Equal(HttpStatusCode.OK,r.StatusCode);var cat=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("01",cat.GetProperty("code").GetString());
  r=await c.PostAsJsonAsync("/api/pipeline/classifications",new{parentCode="01",name="語言"});Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal("A",(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
  int sequence=0;async Task<string> Create(string category,string sub){var response=await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{autoCode=true,categoryCode=category,subcategoryCode=sub,code="IGNORED",name="自動編號"+(++sequence),types=4,hours=1,videoIds=Array.Empty<int>()});response.EnsureSuccessStatusCode();return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;}
  Assert.Equal("NTCU_01_A_001",await Create("01","A"));Assert.Equal("NTCU_01_A_002",await Create("01","A"));Assert.Equal("NTCU_01_X_001",await Create("01","X"));Assert.Equal("NTCU_00_X_001",await Create("00","X"));
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/pipeline/catalog/courses",new{autoCode=true,categoryCode="00",subcategoryCode="A",name="錯誤",types=4,hours=1,videoIds=Array.Empty<int>()})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/pipeline/classifications",new{key="01",parentCode="",name="文化教育"})).StatusCode);
  var preview=await c.GetFromJsonAsync<JsonElement>("/api/pipeline/course-code?categoryCode=01&subcategoryCode=A");Assert.Equal("NTCU_01_A_003",preview.GetProperty("code").GetString());
  using var reader=await app.Admin("reader@example.test","reviewer");Assert.Equal(HttpStatusCode.Forbidden,(await reader.PostAsJsonAsync("/api/pipeline/classifications",new{parentCode="",name="禁止"})).StatusCode);
 }
}
