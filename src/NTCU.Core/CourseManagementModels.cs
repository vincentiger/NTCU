using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public sealed class CourseChapter {
 public int Id {get;set;} public int CourseId {get;set;} public string Title {get;set;}=""; public string Description {get;set;}=""; public int Order {get;set;} public bool Enabled {get;set;}=true;
}
public sealed class CourseRule {
 public int Id {get;set;} public int CourseId {get;set;} public int Version {get;set;} public int WatchSeconds {get;set;}
 public int ScoreMin {get;set;}=60; public string ScorePolicy {get;set;}="highest"; public int RetakeLimit {get;set;}
 public string PassMode {get;set;}="both"; public bool Sequential {get;set;} public bool RequireSurvey {get;set;}
 public DateTime CreatedUtc {get;set;}=DateTime.UtcNow; public string Reason {get;set;}="初始規則";
}
public sealed class ExamPaper {
 public Guid Id {get;set;}=Guid.NewGuid(); public int CourseId {get;set;} public int MemberId {get;set;}
 public string QuestionsJson {get;set;}="[]"; public DateTime StartedUtc {get;set;}=DateTime.UtcNow; public DateTime ExpiresUtc {get;set;}
 public DateTime? SubmittedUtc {get;set;} public int? Score {get;set;} public int Revision {get;set;}=1;
}
public sealed class VideoWatch {
 public int Id {get;set;} public int EnrollmentId {get;set;} public int VideoId {get;set;} public int Seconds {get;set;}
 public double CreditRemainder {get;set;} public string RangesJson {get;set;}="[]"; public Guid SessionId {get;set;} public double LastPosition {get;set;}
 public DateTime LastPingUtc {get;set;} public bool HasBaseline {get;set;} public int Revision {get;set;}=1;
}
public static class CourseManagementModel {
 public static void Configure(ModelBuilder m){
  m.Entity<Course>().Property(x=>x.Revision).IsConcurrencyToken();
  m.Entity<Enrollment>().Property(x=>x.Revision).IsConcurrencyToken();
  m.Entity<ExamPaper>().Property(x=>x.Revision).IsConcurrencyToken();
  m.Entity<VideoWatch>().Property(x=>x.Revision).IsConcurrencyToken();
  m.Entity<CourseChapter>().HasOne<Course>().WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
  m.Entity<CourseRule>().HasOne<Course>().WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
  m.Entity<CourseRule>().HasIndex(x=>new{x.CourseId,x.Version}).IsUnique();
  m.Entity<CourseVideo>().HasOne<CourseChapter>().WithMany().HasForeignKey(x=>x.ChapterId).OnDelete(DeleteBehavior.Restrict);
  m.Entity<Enrollment>().HasOne<CourseRule>().WithMany().HasForeignKey(x=>x.RuleId).OnDelete(DeleteBehavior.Restrict);
  m.Entity<VideoWatch>().HasIndex(x=>new{x.EnrollmentId,x.VideoId}).IsUnique();
  m.Entity<VideoWatch>().HasOne<Enrollment>().WithMany().HasForeignKey(x=>x.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
  m.Entity<ExamPaper>().HasIndex(x=>new{x.MemberId,x.CourseId});
 }
}
