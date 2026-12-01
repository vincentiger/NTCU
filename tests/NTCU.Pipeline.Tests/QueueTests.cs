using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;
using Xunit;
public sealed class QueueTests
{
    private static async Task<TrainingDb> Database()
    {
        var db=new TrainingDb(new DbContextOptionsBuilder<TrainingDb>().UseSqlite($"Data Source={Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".db")}").Options);
        await db.Database.EnsureCreatedAsync();
        var c=new Course{Name="test",OwnerId=1};db.Courses.Add(c);await db.SaveChangesAsync();
        db.MediaJobs.Add(new(){CourseId=c.Id});await db.SaveChangesAsync();db.ChangeTracker.Clear();return db;
    }
    [Fact] public async Task Only_one_claim_and_stale_worker_cannot_complete()
    {
        await using var db=await Database();var queue=new MediaQueue(db);
        var first=await queue.ClaimAsync();Assert.NotNull(first);Assert.Null(await queue.ClaimAsync());
        await db.MediaJobs.Where(j=>j.Id==first.Id).ExecuteUpdateAsync(s=>s.SetProperty(j=>j.LeaseUntilUtc,DateTime.UtcNow.AddSeconds(-1)));
        var second=await queue.ClaimAsync();Assert.NotNull(second);Assert.NotEqual(first.LeaseToken,second.LeaseToken);
        Assert.False(await queue.FinishAsync(first,10,null));Assert.True(await queue.FinishAsync(second,10,null));
        Assert.Equal("Ready",(await db.MediaJobs.AsNoTracking().SingleAsync()).State);
    }
    [Fact] public async Task Failed_jobs_retry_at_most_three_times()
    {
        await using var db=await Database();var queue=new MediaQueue(db);
        for(var i=0;i<3;i++){
            var job=await queue.ClaimAsync();Assert.NotNull(job);Assert.True(await queue.FinishAsync(job,0,"invalid video"));
            await db.MediaJobs.ExecuteUpdateAsync(s=>s.SetProperty(j=>j.NextAttemptUtc,DateTime.UtcNow.AddSeconds(-1)));
        }
        Assert.Equal("Failed",(await db.MediaJobs.AsNoTracking().SingleAsync()).State);Assert.Null(await queue.ClaimAsync());
    }
}
