using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;

public sealed class MediaQueue(TrainingDb db)
{
    public async Task<MediaJob?> ClaimAsync(CancellationToken ct=default)
    {
        var now=DateTime.UtcNow;
        var candidate=await db.MediaJobs.AsNoTracking().Where(j =>
            ((j.State=="Queued" || j.State=="RetryPending") && j.NextAttemptUtc<=now) ||
            (j.State=="Processing" && j.LeaseUntilUtc<now))
            .OrderBy(j=>j.CreatedUtc).FirstOrDefaultAsync(ct);
        if(candidate is null)return null;
        var lease=Guid.NewGuid().ToString("N");
        var changed=await db.MediaJobs.Where(j=>j.Id==candidate.Id && j.State==candidate.State && j.LeaseToken==candidate.LeaseToken &&
            (j.State!="Processing" || j.LeaseUntilUtc<now))
            .ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,"Processing").SetProperty(j=>j.LeaseToken,lease)
                .SetProperty(j=>j.LeaseUntilUtc,now.AddMinutes(2)).SetProperty(j=>j.Attempts,j=>j.Attempts+1)
                .SetProperty(j=>j.UpdatedUtc,now),ct);
        if(changed==0)return null;
        var job=await db.MediaJobs.AsNoTracking().FirstOrDefaultAsync(j=>j.Id==candidate.Id && j.LeaseToken==lease && j.State=="Processing",ct);
        if(job is null)return null; // A paused worker must never adopt a successor's lease.
        db.PipelineAudits.Add(new(){Action="media.processing",CourseId=job.CourseId,Target=job.Id.ToString(),Before=candidate.State,After="Processing",Reason="Worker claimed durable job",CorrelationId=lease});
        await db.SaveChangesAsync(ct);
        return job;
    }
    public async Task<bool> RenewAsync(MediaJob job,CancellationToken ct=default)
    {
        var now=DateTime.UtcNow;
        return await db.MediaJobs.Where(j=>j.Id==job.Id && j.State=="Processing" && j.LeaseToken==job.LeaseToken && j.LeaseUntilUtc>now)
            .ExecuteUpdateAsync(s=>s.SetProperty(j=>j.LeaseUntilUtc,now.AddMinutes(2)),ct)==1;
    }
    public async Task<bool> FinishAsync(MediaJob job,int duration,string? error,CancellationToken ct=default)
    {
        var now=DateTime.UtcNow;
        var failed=error is not null;
        var failures=job.Failures+(failed?1:0);
        var state=!failed?"Ready":failures>=3?"Failed":"RetryPending";
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var changed=await db.MediaJobs.Where(j=>j.Id==job.Id && j.State=="Processing" && j.LeaseToken==job.LeaseToken && j.LeaseUntilUtc>now)
            .ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,state).SetProperty(j=>j.Error,error)
                .SetProperty(j=>j.Failures,failures).SetProperty(j=>j.LeaseUntilUtc,(DateTime?)null)
                .SetProperty(j=>j.NextAttemptUtc,now.AddSeconds(15*Math.Max(1,failures)))
                .SetProperty(j=>j.OutputVersion,failed?null:job.LeaseToken).SetProperty(j=>j.UpdatedUtc,now),ct);
        if(changed==0){await tx.RollbackAsync(ct);return false;}
        if(!failed && job.VideoId!=null)await db.VideoMaterials.Where(v=>v.Id==job.VideoId && v.ActiveMediaId==job.Id).ExecuteUpdateAsync(s=>s.SetProperty(v=>v.DurationSeconds,duration),ct);
        if(!failed)await db.Courses.Where(c=>c.Id==job.CourseId && c.ActiveMediaId==job.Id)
            .ExecuteUpdateAsync(s=>s.SetProperty(c=>c.DurationSeconds,duration),ct);
        db.PipelineAudits.Add(new(){Action=failed?"media.failed":"media.ready",CourseId=job.CourseId,Target=job.Id.ToString(),Before="Processing",After=state,Reason=error??"HLS conversion completed",Result=failed?"failure":"success",CorrelationId=job.LeaseToken!});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return true;
    }
}
