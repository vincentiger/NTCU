using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class EnrollmentEligibility
{
 public static async Task<bool> CanCancelAsync(TrainingDb db,Enrollment e)
 {
  if(e.WatchedSeconds>0||e.AdjustedSeconds!=0||e.PassedUtc!=null||e.BestScore>=0||e.AwardedHours>0||e.WatchedRangesJson.Trim()!="[]")return false;
  return !await db.VideoWatches.AnyAsync(x=>x.EnrollmentId==e.Id&&x.Seconds>0)
   &&!await db.ExamAttempts.AnyAsync(x=>x.MemberId==e.MemberId&&x.CourseId==e.CourseId)
   &&!await db.SurveyResponses.AnyAsync(x=>x.MemberId==e.MemberId&&x.CourseId==e.CourseId)
   &&!await db.WatchSessions.AnyAsync(x=>x.MemberId==e.MemberId&&x.CourseId==e.CourseId&&x.HasBaseline);
 }
}
