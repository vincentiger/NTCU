using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;

public sealed class ArchitectureHelpTests
{
    [Fact] public async Task Only_superadmin_can_read_or_download_architecture_even_with_delegated_permissions()
    {
        await using var app=new PipelineFactory();using var anonymous=app.CreateClient();
        using var reviewer=await app.Admin("reviewer@example.test","reviewer");
        using(var scope=app.Services.CreateScope())await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().UpdateRole(new("reviewer",["roles.manage","settings.read"]));
        using var admin=await app.Admin();
        foreach(var path in new[]{"/api/admin/help/architecture","/api/admin/help/architecture.md","/api/admin/HELP/ARCHITECTURE/","/api/admin/help/threads.png"}){
            Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,(await reviewer.GetAsync(path)).StatusCode);
            var response=await admin.GetAsync(path);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            Assert.Contains("no-store",response.Headers.CacheControl!.ToString());
        }
        var json=await admin.GetFromJsonAsync<JsonElement>("/api/admin/help/architecture");
        var markdown=json.GetProperty("markdown").GetString()!;
        for(int i=1;i<=6;i++)Assert.Contains($"L{i}",markdown);
        Assert.Contains("NTCU_LMS_DevMedia_20261124",markdown);Assert.Contains("PBKDF2",markdown);
        var download=await admin.GetAsync("/api/admin/help/architecture.md");
        Assert.Equal(markdown,await download.Content.ReadAsStringAsync());
        Assert.Equal("attachment",download.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(HttpStatusCode.NotFound,(await anonymous.GetAsync("/docs/architecture/six-layers.md")).StatusCode);
        var image=await admin.GetAsync("/api/admin/help/threads.png");
        Assert.Equal("image/png",image.Content.Headers.ContentType!.MediaType);
        var original=await File.ReadAllBytesAsync(Path.GetFullPath("../../../../../docs/architecture/images/system-threads.png",AppContext.BaseDirectory));
        Assert.Equal(original,await image.Content.ReadAsByteArrayAsync());
    }
}
