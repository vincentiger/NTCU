using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

public sealed class VideoNamesTests {
 [Fact] public async Task Save_rejects_duplicate_code_and_name_but_allows_own_unchanged_values(){
  await using var app=new PipelineFactory();using var c=await app.Admin();
  object Draft(string code,string name)=>new{code,name,requireWatch=true,hours=0,playbackScope="AssignedCourses"};
  var result=await c.PostAsJsonAsync("/api/pipeline/videos",Draft("COURSE-01","課程-01"));result.EnsureSuccessStatusCode();var id=(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
  result=await c.PostAsJsonAsync("/api/pipeline/videos",Draft("course-01","其他名稱"));Assert.Equal(HttpStatusCode.Conflict,result.StatusCode);Assert.Contains("影片編號",await result.Content.ReadAsStringAsync());
  result=await c.PostAsJsonAsync("/api/pipeline/videos",Draft("OTHER"," 課程-01 "));Assert.Equal(HttpStatusCode.Conflict,result.StatusCode);Assert.Contains("影片名稱",await result.Content.ReadAsStringAsync());
  (await c.PostAsJsonAsync($"/api/pipeline/videos/{id}",Draft("COURSE-01","課程-01"))).EnsureSuccessStatusCode();
  result=await c.PostAsJsonAsync("/api/pipeline/videos",Draft("SECOND","Demo"));result.EnsureSuccessStatusCode();
  result=await c.PostAsJsonAsync($"/api/pipeline/videos/{id}",Draft("COURSE-01"," demo "));Assert.Equal(HttpStatusCode.Conflict,result.StatusCode);
 }
}
