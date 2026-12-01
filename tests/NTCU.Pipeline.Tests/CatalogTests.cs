using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using NTCUTrainingWeb;

public sealed class CatalogTests
{
    static object Course(string code, int[] videos) => new {code,name="共用教材課程-"+code,types=4,hours=2.5,classroom="N",instructor="講師",category="文化",videoIds=videos};
    [Fact] public async Task Shared_upload_transcodes_once_and_unlink_revokes_only_that_course_grant()
    {
        await using var app=new PipelineFactory();using var admin=await app.Admin();
        var created=await admin.PostAsJsonAsync("/api/pipeline/videos",new{code="SHARED",name="共用影片",requireWatch=true});
        var vid=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var courses=new List<int>();
        foreach(var code in new[]{"FIRST","SECOND"}){
            var c=await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",Course(code,[vid]));courses.Add((await c.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
        }
        var fixture=Path.GetFullPath("../../../../../src/NTCUTrainingWeb/wwwroot/media/sample_training.mp4",AppContext.BaseDirectory);
        using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(await File.ReadAllBytesAsync(fixture)),"file","shared.mp4");
        Assert.Equal(HttpStatusCode.Accepted,(await admin.PostAsync($"/api/pipeline/videos/{vid}/media",form)).StatusCode);
        using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var queue=new MediaQueue(db);var job=await queue.ClaimAsync();Assert.NotNull(job);Assert.Equal(vid,job.VideoId);Assert.Equal("SHARED.mp4",job.OriginalName);Assert.Null(job.CourseId);
        var seconds=await new HlsTranscoder(scope.ServiceProvider.GetRequiredService<MediaStorage>(),scope.ServiceProvider.GetRequiredService<IConfiguration>()).ConvertAsync(job,CancellationToken.None);
        Assert.True(await queue.FinishAsync(job,seconds,null));Assert.Equal(1,await db.MediaJobs.CountAsync());
        Assert.Equal(seconds,(await db.VideoMaterials.AsNoTracking().SingleAsync()).DurationSeconds);
        var urls=new List<Uri>();foreach(var id in courses){var response=await admin.PostAsJsonAsync($"/api/pipeline/catalog/courses/{id}/videos/{vid}/playback",new{});Assert.Equal(HttpStatusCode.OK,response.StatusCode);urls.Add(new Uri((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!));}
        Assert.Equal(urls[0].AbsolutePath,urls[1].AbsolutePath);Assert.NotEqual(urls[0].Query,urls[1].Query);
        await using var mediaApp=new MediaFactory(app.Root);using var media=mediaApp.CreateClient();
        Assert.Equal(HttpStatusCode.OK,(await media.GetAsync(urls[0].PathAndQuery)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync($"/api/pipeline/catalog/courses/{courses[0]}",Course("FIRST",[]))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(urls[0].PathAndQuery)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await media.GetAsync(urls[1].PathAndQuery)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await admin.PostAsJsonAsync($"/api/pipeline/catalog/courses/{courses[0]}/videos/{vid}/playback",new{})).StatusCode);
        await admin.PostAsJsonAsync($"/api/pipeline/catalog/courses/{courses[0]}",Course("FIRST",[vid]));
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(urls[0].PathAndQuery)).StatusCode);
        // A request that read the old link before unlinking must not become valid after re-linking.
        var old=await db.PlaybackGrants.AsNoTracking().FirstAsync(g=>g.CourseId==courses[0]);var late=GrantTokens.New();
        db.PlaybackGrants.Add(new(){TokenHash=GrantTokens.Hash(late),CourseId=old.CourseId,VideoId=old.VideoId,RelationKey=old.RelationKey,MediaId=old.MediaId,UserId=old.UserId,SessionId=old.SessionId,OutputVersion=old.OutputVersion,ExpiresUtc=DateTime.UtcNow.AddMinutes(5)});await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(urls[0].AbsolutePath+"?token="+late)).StatusCode);
        // Model a migrated course's original pointer; the legacy endpoint must follow its current catalog asset.
        await db.Courses.Where(c=>c.Id==courses[1]).ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ActiveMediaId,job.Id));
        using var replace=new MultipartFormDataContent();replace.Add(new ByteArrayContent(await File.ReadAllBytesAsync(fixture)),"file","replacement.mp4");
        Assert.Equal(HttpStatusCode.Accepted,(await admin.PostAsync($"/api/pipeline/videos/{vid}/media",replace)).StatusCode);
        var replacement=await queue.ClaimAsync();Assert.NotNull(replacement);
        var replacementSeconds=await new HlsTranscoder(scope.ServiceProvider.GetRequiredService<MediaStorage>(),scope.ServiceProvider.GetRequiredService<IConfiguration>()).ConvertAsync(replacement,CancellationToken.None);
        Assert.True(await queue.FinishAsync(replacement,replacementSeconds,null));
        var legacy=await admin.PostAsJsonAsync($"/api/pipeline/courses/{courses[1]}/playback",new{});Assert.Equal(HttpStatusCode.OK,legacy.StatusCode);
        var legacyUrl=new Uri((await legacy.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!);Assert.Contains(replacement.Id.ToString(),legacyUrl.AbsolutePath);
        Assert.Equal(HttpStatusCode.OK,(await media.GetAsync(legacyUrl.PathAndQuery)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await media.GetAsync(urls[1].PathAndQuery)).StatusCode);
        Assert.Equal(0,await db.WatchSessions.CountAsync());Assert.Equal(0,await db.Enrollments.CountAsync());
    }
    [Fact] public async Task Catalog_attachments_remain_private_and_validate_format()
    {
        await using var app=new PipelineFactory();using var admin=await app.Admin();using var other=await app.Admin("other@example.test","course_admin");
        var c=await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",Course("FILES",[]));var id=(await c.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        using var bad=new MultipartFormDataContent();bad.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>")),"file","cover.png");
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsync($"/api/pipeline/catalog/courses/{id}/files/cover",bad)).StatusCode);
        using var good=new MultipartFormDataContent();good.Add(new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\nfixture")),"file","notes.pdf");good.Add(new StringContent("false"),"downloadable");
        var upload=await admin.PostAsync($"/api/pipeline/catalog/courses/{id}/files/material",good);Assert.Equal(HttpStatusCode.OK,upload.StatusCode);
        var fileId=(await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();var path=$"/api/pipeline/catalog/files/{fileId}";
        Assert.Equal(HttpStatusCode.OK,(await admin.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(path)).StatusCode);
        using var anonymous=app.CreateClient();Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(path)).StatusCode);
        var list=await admin.GetFromJsonAsync<JsonElement>($"/api/pipeline/catalog/courses/{id}/files");Assert.False(list[0].GetProperty("downloadable").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound,(await other.PostAsJsonAsync(path+"/settings",new{downloadable=true})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync(path+"/settings",new{downloadable=true})).StatusCode);
        list=await admin.GetFromJsonAsync<JsonElement>($"/api/pipeline/catalog/courses/{id}/files");Assert.True(list[0].GetProperty("downloadable").GetBoolean());
    }
    [Fact] public async Task Catalog_shares_video_between_courses_and_validates_metadata_and_ownership()
    {
        await using var app=new PipelineFactory();using var admin=await app.Admin();
        var created=await admin.PostAsJsonAsync("/api/pipeline/videos",new{code="V001",name="文化教材",hours=1.5,requireWatch=true});
        Assert.Equal(HttpStatusCode.Created,created.StatusCode);
        var video=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var c1=await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",Course("C001",[video]));
        var c2=await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",Course("C002",[video]));
        Assert.Equal(HttpStatusCode.Created,c1.StatusCode);Assert.Equal(HttpStatusCode.Created,c2.StatusCode);
        var id=(await c1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var detail=await admin.GetFromJsonAsync<JsonElement>($"/api/pipeline/catalog/courses/{id}");
        Assert.Equal(4,detail.GetProperty("types").GetInt32());Assert.Equal(2.5,detail.GetProperty("hours").GetDouble());
        Assert.Equal(video,detail.GetProperty("videoIds")[0].GetInt32());
        var list=await admin.GetFromJsonAsync<JsonElement>("/api/pipeline/videos");
        Assert.Equal(2,list[0].GetProperty("courseCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",Course("C001",[]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/pipeline/catalog/courses",new{code="BAD",name="無型態",types=8})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/pipeline/videos",new{code="V002",name="日期錯誤",requireWatch=true,availableFrom="2026-12-01",availableUntil="2026-11-01"})).StatusCode);
        using var other=await app.Admin("other@example.test","course_admin");
        Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync($"/api/pipeline/catalog/courses/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await other.PostAsJsonAsync($"/api/pipeline/videos/{video}",new{code="V001",name="越權",requireWatch=true})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await other.PostAsJsonAsync("/api/pipeline/catalog/courses",Course("C003",[video]))).StatusCode);
        admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/pipeline/videos",new{code="V003",name="無csrf"})).StatusCode);
    }
}
