using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public sealed class PipelineFactory : WebApplicationFactory<TokenService>
{
    public Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor? Interceptor {get;set;}
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "ntcu-tests-" + Guid.NewGuid().ToString("N"));
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(Root);
        builder.UseEnvironment("Development");
        builder.UseContentRoot(Root);
        builder.UseWebRoot(Path.GetFullPath("../../../../../src/NTCUTrainingWeb/wwwroot", AppContext.BaseDirectory));
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string,string?> {
            ["Reminders:Enabled"]="false", ["Certificates:Enabled"]="false", ["Database:Provider"]="Sqlite", ["Database:ConnectionString"]=$"Data Source={Root}/test.db",
            ["Database:InitializeMode"]="EnsureCreated", ["Media:StorageRoot"]=Path.Combine(Root,"media"),
            ["Media:PublicBaseUrl"]="http://localhost:5082", ["Administration:AdminEmail"]=""
        }));
        if(Interceptor!=null)builder.ConfigureServices(s=>{
            foreach(var entry in s.Where(x=>x.ServiceType==typeof(Microsoft.EntityFrameworkCore.DbContextOptions<TrainingDb>)).ToArray())s.Remove(entry);
            s.AddDbContext<TrainingDb>(o=>{Microsoft.EntityFrameworkCore.SqliteDbContextOptionsBuilderExtensions.UseSqlite(o,$"Data Source={Root}/test.db");o.AddInterceptors(Interceptor);});
        });
    }
    public async Task<HttpClient> Admin(string email="admin@example.test", string role="system_admin")
    {
        var client=CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false });
        using var scope=Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
        var user=new Member{Name="測試管理員",Email=email,EmailVerified=true,PasswordHash=Passwords.Hash("Test-password-123!")};
        db.Members.Add(user); await db.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().Assign(new(user.Id,[role]));
        await RefreshCsrf(client);
        var response=await client.PostAsJsonAsync("/api/admin/auth/login",new{email,password="Test-password-123!"});
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        await RefreshCsrf(client);
        return client;
    }
    public static async Task RefreshCsrf(HttpClient client)
    {
        var data=await client.GetFromJsonAsync<JsonElement>("/api/admin/auth/session");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",data.GetProperty("csrf").GetString());
    }
}
public sealed class PipelineApiTests
{
    [Fact] public async Task Admin_recovery_does_not_expose_reset_links_when_mail_is_unconfigured()
    {
        await using var app=new PipelineFactory();using var c=app.CreateClient();
        await PipelineFactory.RefreshCsrf(c);
        var result=await c.PostAsJsonAsync("/api/admin/auth/forgot",new{email="admin@example.test"});
        Assert.Equal(HttpStatusCode.ServiceUnavailable,result.StatusCode);
        Assert.DoesNotContain("devLink",await result.Content.ReadAsStringAsync());
    }
    [Fact] public async Task Anonymous_can_open_login_shell_but_cannot_read_pipeline()
    {
        await using var app=new PipelineFactory();
        using var c=app.CreateClient(new(){AllowAutoRedirect=false});
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/pipeline/courses")).StatusCode);
        var shell=await c.GetAsync("/admin-acorn-ecommerce/Dashboard.html");
        Assert.Equal(HttpStatusCode.OK,shell.StatusCode);
        var oldLogin=await c.GetAsync("/admin/login.html");
        Assert.Equal(HttpStatusCode.Redirect,oldLogin.StatusCode);
        Assert.Equal("/admin-acorn-ecommerce/Dashboard.html",oldLogin.Headers.Location!.OriginalString);
    }
    [Fact] public async Task Admin_creates_persisted_draft_with_audit_and_requires_csrf()
    {
        await using var app=new PipelineFactory(); using var c=await app.Admin();
        var result=await c.PostAsJsonAsync("/api/pipeline/courses",new{name="測試課程",category="文化",description="課程說明"});
        Assert.Equal(HttpStatusCode.Created,result.StatusCode);
        var course=await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(course.GetProperty("id").GetInt32()>0);
        Assert.False(course.GetProperty("published").GetBoolean());
        var listResponse=await c.GetAsync("/api/pipeline/courses");
        Assert.True(listResponse.IsSuccessStatusCode,(await listResponse.Content.ReadAsStringAsync()).Split("HEADERS")[0]);
        var list=await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(list.EnumerateArray(),x=>x.GetProperty("name").GetString()=="測試課程");
        var audit=await c.GetFromJsonAsync<JsonElement>("/api/pipeline/audit");
        Assert.Contains(audit.EnumerateArray(),x=>x.GetProperty("action").GetString()=="course.created");
        c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/pipeline/courses",new{name="不能新增"})).StatusCode);
    }
    [Fact] public async Task Reviewer_cannot_create_and_bad_login_is_denied()
    {
        await using var app=new PipelineFactory(); using var c=await app.Admin(role:"reviewer");
        Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/pipeline/courses",new{name="越權"})).StatusCode);
        var bad=await c.PostAsJsonAsync("/api/admin/auth/login",new{email="admin@example.test",password="wrong"});
        Assert.Equal(HttpStatusCode.Unauthorized,bad.StatusCode);
    }
    [Fact] public async Task Invalid_upload_is_rejected_and_unready_playback_has_no_grant()
    {
        await using var app=new PipelineFactory(); using var c=await app.Admin();
        var created=await c.PostAsJsonAsync("/api/pipeline/courses",new{name="教材測試",category="文化",description=""});
        Assert.Equal(HttpStatusCode.Created,created.StatusCode);
        var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        using var form=new MultipartFormDataContent(); form.Add(new ByteArrayContent([1,2,3]),"file","bad.exe");
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync($"/api/pipeline/courses/{id}/media",form)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync($"/api/pipeline/courses/{id}/playback",new{})).StatusCode);
    }
}
