using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public class MediaCapacityTests {
 [Fact] public async Task Capacity_endpoint_reports_unconfigured_without_budget(){
  await using var app=new WebApplicationFactory<MediaProgram>().WithWebHostBuilder(b=>b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["Media:CapacityMbps"]="0"})));
  using var client=app.CreateClient();
  await Task.Delay(200);
  var response=await client.GetAsync("/health/capacity");response.EnsureSuccessStatusCode();
  var value=await response.Content.ReadFromJsonAsync<JsonElement>();
  Assert.Equal("unconfigured",value.GetProperty("status").GetString());
  Assert.Equal("no-store",response.Headers.CacheControl?.ToString());
 }
}
