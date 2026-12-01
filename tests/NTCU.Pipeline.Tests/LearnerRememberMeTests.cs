using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public class LearnerRememberMeTests
{
 [Theory]
 [InlineData(false)]
 [InlineData(true)]
 public async Task Login_sets_persistent_cookie_only_when_requested(bool rememberMe)
 {
  await using var app=new PipelineFactory();
  using(var scope=app.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
   db.Members.Add(new Member{Name="Remember",Email="remember@example.test",EmailVerified=true,PasswordHash=Passwords.Hash("Test-password-123!")});
   await db.SaveChangesAsync();
  }
  using var client=app.CreateClient();
  var session=await client.GetFromJsonAsync<JsonElement>("/api/session");
  client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.GetProperty("csrf").GetString());
  var response=await client.PostAsJsonAsync("/api/login",new{email="remember@example.test",password="Test-password-123!",rememberMe});
  response.EnsureSuccessStatusCode();
  var cookie=response.Headers.GetValues("Set-Cookie").Single(x=>x.StartsWith("NTCU.LMS.Training.Session="));
  Assert.Equal(rememberMe,cookie.Contains("expires=",StringComparison.OrdinalIgnoreCase));
  Assert.Contains("httponly",cookie.ToLowerInvariant());
 }
}
