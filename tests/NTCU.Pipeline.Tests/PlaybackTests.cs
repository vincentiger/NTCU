using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NTCUTrainingWeb;
using Xunit;
public sealed class MediaFactory(string root):WebApplicationFactory<MediaProgram>
{
    protected override void ConfigureWebHost(IWebHostBuilder b)=>b.UseEnvironment("Development").ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{
        ["Database:Provider"]="Sqlite",["Database:ConnectionString"]=$"Data Source={root}/test.db",["Media:StorageRoot"]=Path.Combine(root,"media")
    }));
}
public sealed class PlaybackTests
{
    [Theory][InlineData(false)][InlineData(true)] public async Task Real_ffmpeg_hls_requires_matching_unexpired_grant_and_logout_revokes(bool approvedApplicant)
    {
        await using var app=new PipelineFactory();using var admin=await app.Admin();
        if(approvedApplicant){using var approvalScope=app.Services.CreateScope();var approvalDb=approvalScope.ServiceProvider.GetRequiredService<TrainingDb>();var member=await approvalDb.Members.SingleAsync();member.EmailVerified=false;member.AdminApprovalStatus="Approved";member.AdminApprovedRole="course_admin";await approvalDb.SaveChangesAsync();}
        var created=await admin.PostAsJsonAsync("/api/pipeline/courses",new{name="HLS 整合測試",category="測試",description=""});
        var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var fixture=Path.GetFullPath("../../../../../src/NTCUTrainingWeb/wwwroot/media/sample_training.mp4",AppContext.BaseDirectory);
        using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(await File.ReadAllBytesAsync(fixture)),"file","sample.mp4");
        var uploaded=await admin.PostAsync($"/api/pipeline/courses/{id}/media",form);Assert.Equal(HttpStatusCode.Accepted,uploaded.StatusCode);
        using(var duplicate=new MultipartFormDataContent()){duplicate.Add(new ByteArrayContent(await File.ReadAllBytesAsync(fixture)),"file","sample.mp4");Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsync($"/api/pipeline/courses/{id}/media",duplicate)).StatusCode);}
        using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var queue=new MediaQueue(db);
        var job=await queue.ClaimAsync();Assert.NotNull(job);
        var config=scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var seconds=await new HlsTranscoder(scope.ServiceProvider.GetRequiredService<MediaStorage>(),config).ConvertAsync(job,CancellationToken.None);
        Assert.True(seconds>0);Assert.True(await queue.FinishAsync(job,seconds,null));
        var response=await admin.PostAsJsonAsync($"/api/pipeline/courses/{id}/playback",new{});Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var url=new Uri((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!);
        await using var mediaApp=new MediaFactory(app.Root);using var media=mediaApp.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(url.AbsolutePath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(url.AbsolutePath+"?token="+new string('a',64))).StatusCode);
        var master=await media.GetStringAsync(url.PathAndQuery);Assert.Contains("original.m3u8?token=",master);Assert.DoesNotContain("360p",master);Assert.DoesNotContain("720p",master);
        var variant=master.Split('\n').First(x=>x.StartsWith("original"));
        var playlist=await media.GetStringAsync($"/hls/{job.Id}/{variant}");
        var segment=playlist.Split('\n').First(x=>!x.StartsWith('#')&&!string.IsNullOrWhiteSpace(x));
        Assert.NotEmpty(await media.GetByteArrayAsync($"/hls/{job.Id}/{segment}"));
        // Older published HLS names remain accessible under the same authorization.
        var outDir=scope.ServiceProvider.GetRequiredService<MediaStorage>().Output(job.Id,job.LeaseToken!);
        await File.WriteAllTextAsync(Path.Combine(outDir,"360p.m3u8"),"#EXTM3U\n#EXT-X-ENDLIST\n");
        Assert.Equal(HttpStatusCode.OK,(await media.GetAsync($"/hls/{job.Id}/360p.m3u8"+url.Query)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync($"/hls/{Guid.NewGuid()}/master.m3u8"+url.Query)).StatusCode);
        await db.PlaybackGrants.ExecuteUpdateAsync(s=>s.SetProperty(g=>g.ExpiresUtc,DateTime.UtcNow.AddSeconds(-1)));
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(url.PathAndQuery)).StatusCode);
        var renewed=await admin.PostAsJsonAsync($"/api/pipeline/courses/{id}/playback",new{});
        var newUrl=new Uri((await renewed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!);
        Assert.Equal(HttpStatusCode.OK,(await media.GetAsync(newUrl.PathAndQuery)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/auth/logout",new{})).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(newUrl.PathAndQuery)).StatusCode);
        // Simulate a grant request committing just after logout revoked existing rows.
        var previous=await db.PlaybackGrants.AsNoTracking().OrderByDescending(g=>g.ExpiresUtc).FirstAsync();
        var lateToken=GrantTokens.New();
        db.PlaybackGrants.Add(new(){TokenHash=GrantTokens.Hash(lateToken),MediaId=job.Id,UserId=previous.UserId,SessionId=previous.SessionId,OutputVersion=job.LeaseToken!,ExpiresUtc=DateTime.UtcNow.AddMinutes(5)});
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync($"/hls/{job.Id}/master.m3u8?token={lateToken}")).StatusCode);
    }
    [Fact] public async Task Course_admin_cannot_access_other_owner_or_bypass_via_legacy_update()
    {
        await using var app=new PipelineFactory();using var owner=await app.Admin();using var other=await app.Admin("other@example.test","course_admin");
        var created=await owner.PostAsJsonAsync("/api/pipeline/courses",new{name="私有草稿",category="",description=""});
        var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NotFound,(await other.PostAsJsonAsync($"/api/pipeline/courses/{id}/playback",new{})).StatusCode);
        var legacyList=await other.GetFromJsonAsync<JsonElement>("/api/admin/courses");
        Assert.DoesNotContain(legacyList.EnumerateArray(),x=>x.GetProperty("id").GetInt32()==id);
        var legacy=await other.PostAsJsonAsync("/api/admin/courses",new{id,name="覆蓋",category="",description="",durationSeconds=10,requiredSeconds=10,passingScore=60,videoUrl=(string?)null,published=true});
        Assert.Equal(HttpStatusCode.Conflict,legacy.StatusCode);
    }
}
