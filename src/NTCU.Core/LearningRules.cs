using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class LearningRules {
 public static CourseRule Legacy(Course c)=>new(){CourseId=c.Id,Version=0,WatchSeconds=c.RequiredSeconds,ScoreMin=c.PassingScore};
 public static async Task<CourseRule> Rule(TrainingDb db,Course c,Enrollment e)=>e.RuleId is int r?await db.CourseRules.SingleAsync(x=>x.Id==r):Legacy(c);
 public static int EffectiveSeconds(Enrollment e)=>Math.Max(0,e.WatchedSeconds+e.AdjustedSeconds);
 public static async Task<int> Score(TrainingDb db,Enrollment e,CourseRule rule){
  var scores=await db.ExamAttempts.Where(x=>x.CourseId==e.CourseId&&x.MemberId==e.MemberId).OrderBy(x=>x.SubmittedUtc).ThenBy(x=>x.Id).Select(x=>x.Score).ToListAsync();
  return scores.Count==0?e.BestScore:rule.ScorePolicy=="latest"?scores[^1]:rule.ScorePolicy=="first"?scores[0]:scores.Max();
 }
 public static bool Meets(CourseRule r,int seconds,int score,bool survey)=>
  (r.PassMode=="watch_only"?seconds>=r.WatchSeconds:r.PassMode=="exam_only"?score>=r.ScoreMin:seconds>=r.WatchSeconds&&score>=r.ScoreMin)&&(!r.RequireSurvey||survey);
 public static async Task<bool> Complete(TrainingDb db,Course c,Enrollment e){
  if(e.PassedUtc!=null)return true;if(e.CertificateRevokedUtc!=null)return false;var r=await Rule(db,c,e);var score=await Score(db,e,r);
  var passed=Meets(r,EffectiveSeconds(e),score,!r.RequireSurvey||await db.SurveyResponses.AnyAsync(x=>x.MemberId==e.MemberId&&x.CourseId==c.Id));
  if(passed){e.PassedUtc=DateTime.UtcNow;e.AwardedHours=c.Hours;e.Revision++;}return passed;
 }
 public static bool Available(Course c,DateTime now)=>c.Published&&!c.Archived&&(c.PublishDate==null||c.PublishDate<=now)&&(c.UnpublishDate==null||c.UnpublishDate.Value.Date.AddDays(1)>now);
}
