using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public sealed class AdminRegistrationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remember_me_controls_cookie_persistence(bool rememberMe)
    {
        await using var app=new PipelineFactory();using var admin=await app.Admin();
        using var user=await Anonymous(app);
        var result=await user.PostAsJsonAsync("/api/admin/auth/login",new{email="admin@example.test",password="Test-password-123!",rememberMe});
        Assert.Equal(HttpStatusCode.OK,result.StatusCode);
        var cookie=Assert.Single(result.Headers.GetValues("Set-Cookie").Where(x=>x.StartsWith("NTCU.LMS.Admin.Session=")));
        Assert.Equal(rememberMe,cookie.Contains("expires=",StringComparison.OrdinalIgnoreCase));
        if(rememberMe){
            var parsed=Microsoft.Net.Http.Headers.SetCookieHeaderValue.Parse(cookie);
            Assert.InRange(parsed.Expires!.Value,DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1),DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));
        }
        Assert.Contains("httponly",cookie,StringComparison.OrdinalIgnoreCase);
        await PipelineFactory.RefreshCsrf(user);
        Assert.Equal(HttpStatusCode.OK,(await user.PostAsJsonAsync("/api/admin/auth/logout",new{})).StatusCode);
        var session=await user.GetFromJsonAsync<JsonElement>("/api/admin/auth/session");
        Assert.Equal(JsonValueKind.Null,session.GetProperty("user").ValueKind);
    }
    [Fact] public async Task Account_name_is_unique_and_can_login_only_after_approval()
    {
        await using var app=new PipelineFactory();using var user=await Anonymous(app);
        const string password="Staff-password-123!";
        Assert.Equal(HttpStatusCode.Created,(await user.PostAsJsonAsync("/api/admin/auth/register",new{accountName=" Staff01 ",email="staff01@example.test",password})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await user.PostAsJsonAsync("/api/admin/auth/register",new{accountName="STAFF01",email="different@example.test",password})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await user.PostAsJsonAsync("/api/admin/auth/register",new{accountName="admin",email="reserved@example.test",password})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await user.PostAsJsonAsync("/api/admin/auth/register",new{accountName="user@example.test",email="other@example.test",password})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email="STAFF01",password})).StatusCode);
        using var admin=await app.Admin();
        var list=await admin.GetFromJsonAsync<JsonElement>("/api/admin/registrations");
        var row=Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal("staff01",row.GetProperty("accountName").GetString());
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync($"/api/admin/registrations/{row.GetProperty("id").GetInt32()}/review",new{approve=true,role="course_admin"})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email=" STAFF01 ",password})).StatusCode);
        using var emailUser=await Anonymous(app);
        Assert.Equal(HttpStatusCode.OK,(await emailUser.PostAsJsonAsync("/api/admin/auth/login",new{email="staff01@example.test",password})).StatusCode);
    }
    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("admin'; DROP TABLE Members; --")]
    public async Task Sql_injection_text_cannot_bypass_login(string login)
    {
        await using var app=new PipelineFactory();using var admin=await app.Admin();
        using var user=await Anonymous(app);
        Assert.Equal(HttpStatusCode.Unauthorized,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email=login,password="Test-password-123!"})).StatusCode);
        var session=await user.GetFromJsonAsync<JsonElement>("/api/admin/auth/session");
        Assert.Equal(JsonValueKind.Null,session.GetProperty("user").ValueKind);
        Assert.Equal(HttpStatusCode.OK,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email="admin@example.test",password="Test-password-123!"})).StatusCode);
    }
    [Fact] public async Task Explicit_development_setup_allows_admin_alias_with_requested_password()
    {
        await using var app=new PipelineFactory();using var existing=await app.Admin("admin@ntcu.local");
        await AdminSetup.ConfigureDevelopmentAsync(app.Services,"admin@ntcu.local","admin","admin");
        using var c=await Anonymous(app);
        Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/admin/auth/login",new{email="admin",password="admin"})).StatusCode);
        var session=await c.GetFromJsonAsync<JsonElement>("/api/admin/auth/session");
        Assert.True(session.GetProperty("canReviewRegistrations").GetBoolean());
        await PipelineFactory.RefreshCsrf(c);
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.PostAsJsonAsync("/api/admin/auth/login",new{email="admin",password="wrong"})).StatusCode);
    }
    static async Task<HttpClient> Anonymous(PipelineFactory app)
    {
        var c=app.CreateClient(new(){AllowAutoRedirect=false});
        await PipelineFactory.RefreshCsrf(c);return c;
    }
    static Task<HttpResponseMessage> Register(HttpClient c,string email="staff@example.test",string? password="Staff-password-123!") =>
        c.PostAsJsonAsync("/api/admin/auth/register",new{name="新承辦人",email,password,role="system_admin"});

    [Fact] public async Task Registration_requires_approval_then_login_receives_only_selected_role()
    {
        await using var app=new PipelineFactory();using var user=await Anonymous(app);
        var registered=await Register(user);Assert.Equal(HttpStatusCode.Created,registered.StatusCode);
        var blocked=await user.PostAsJsonAsync("/api/admin/auth/login",new{email="staff@example.test",password="Staff-password-123!"});
        Assert.Equal(HttpStatusCode.Forbidden,blocked.StatusCode);Assert.Contains("待核准",await blocked.Content.ReadAsStringAsync());
        using var admin=await app.Admin();
        var list=await admin.GetFromJsonAsync<JsonElement>("/api/admin/registrations");
        var row=Assert.Single(list.GetProperty("items").EnumerateArray());var id=row.GetProperty("id").GetInt32();
        Assert.Equal("Pending",row.GetProperty("status").GetString());
        Assert.DoesNotContain("password",row.ToString(),StringComparison.OrdinalIgnoreCase);
        var approved=await admin.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=true,role="course_admin",reason="承辦人核對完成"});
        Assert.Equal(HttpStatusCode.OK,approved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=false,reason="重複審核"})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email="staff@example.test",password="Staff-password-123!"})).StatusCode);
        await PipelineFactory.RefreshCsrf(user);
        var session=await user.GetFromJsonAsync<JsonElement>("/api/admin/auth/session");
        Assert.False(session.GetProperty("canReviewRegistrations").GetBoolean());
        Assert.DoesNotContain(session.GetProperty("permissions").EnumerateArray(),x=>x.GetString()=="roles.manage");
        Assert.Equal(HttpStatusCode.Created,(await user.PostAsJsonAsync("/api/pipeline/courses",new{name="核准後建立課程"})).StatusCode);
        var audit=await admin.GetFromJsonAsync<JsonElement>("/api/pipeline/audit");
        Assert.Contains(audit.EnumerateArray(),x=>x.GetProperty("action").GetString()=="registration.approved");
    }
    [Fact] public async Task Only_superadmin_can_review_and_pending_cannot_bypass_with_legacy_roles()
    {
        await using var app=new PipelineFactory();using var user=await Anonymous(app);Assert.Equal(HttpStatusCode.Created,(await Register(user)).StatusCode);
        using var reviewer=await app.Admin(role:"reviewer");
        using(var scope=app.Services.CreateScope())await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().UpdateRole(new("reviewer",["roles.manage"]));
        Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.GetAsync("/api/admin/registrations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/assignments",new{memberId=1,roles=new[]{"system_admin"}})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/ASSIGNMENTS",new{memberId=1,roles=new[]{"system_admin"}})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync("/api/admin/assignments/",new{memberId=1,roles=new[]{"system_admin"}})).StatusCode);
        using var admin=await app.Admin("super@example.test");
        var list=await admin.GetFromJsonAsync<JsonElement>("/api/admin/registrations");var id=list.GetProperty("items")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=true,role="course_admin"})).StatusCode);
        using(var scope=app.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var member=await db.Members.FindAsync(id);member!.EmailVerified=true;await db.SaveChangesAsync();
            await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().Assign(new(id,["system_admin"]));
        }
        Assert.Equal(HttpStatusCode.Forbidden,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email="staff@example.test",password="Staff-password-123!"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=true,role="system_admin"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=false,reason=""})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=false,reason="申請資料不符"})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await user.PostAsJsonAsync("/api/admin/auth/login",new{email="staff@example.test",password="Staff-password-123!"})).StatusCode);
        admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync($"/api/admin/registrations/{id}/review",new{approve=true,role="course_admin"})).StatusCode);
    }
    [Fact] public async Task Registration_validates_input_duplicate_and_csrf()
    {
        await using var app=new PipelineFactory();using var c=await Anonymous(app);
        Assert.Equal(HttpStatusCode.BadRequest,(await Register(c,password:null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Register(c,email:"admin",password:"short")).StatusCode);
        Assert.Equal(HttpStatusCode.Created,(await Register(c)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Register(c,email:" STAFF@EXAMPLE.TEST ")).StatusCode);
        c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest,(await Register(c,email:"other@example.test")).StatusCode);
    }
}
