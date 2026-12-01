using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NTCUTrainingWeb;
using Xunit;
public sealed class LeaseRaceTests
{
    sealed class ReclaimBeforeRead : DbCommandInterceptor
    {
        public bool Armed; int selects;
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
        {
            if(Armed && command.CommandText.Contains("SELECT") && command.CommandText.Contains("MediaJobs") && ++selects==2){
                await using var reclaim=command.Connection!.CreateCommand();
                reclaim.CommandText="UPDATE MediaJobs SET LeaseToken = 'bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb' WHERE State = 'Processing'";
                await reclaim.ExecuteNonQueryAsync(ct);
            }
            return result;
        }
    }
    [Fact] public async Task Worker_losing_claim_before_read_must_not_receive_successors_lease()
    {
        var interceptor=new ReclaimBeforeRead();
        var options=new DbContextOptionsBuilder<TrainingDb>().UseSqlite($"Data Source={Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".db")}").AddInterceptors(interceptor).Options;
        await using var db=new TrainingDb(options);await db.Database.EnsureCreatedAsync();
        var course=new Course{Name="race"};db.Courses.Add(course);await db.SaveChangesAsync();
        db.MediaJobs.Add(new(){CourseId=course.Id});await db.SaveChangesAsync();db.ChangeTracker.Clear();
        interceptor.Armed=true;
        Assert.Null(await new MediaQueue(db).ClaimAsync());
    }
}
