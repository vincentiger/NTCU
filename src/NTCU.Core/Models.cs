using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public sealed class TrainingDb(DbContextOptions<TrainingDb> options) : DbContext(options)
{
    public DbSet<CourseReminderPreference> CourseReminderPreferences => Set<CourseReminderPreference>();
    public DbSet<CourseReminderNotice> CourseReminderNotices => Set<CourseReminderNotice>();
    public DbSet<CertificateDelivery> CertificateDeliveries => Set<CertificateDelivery>();
    public DbSet<CourseChapter> CourseChapters => Set<CourseChapter>(); public DbSet<CourseRule> CourseRules => Set<CourseRule>(); public DbSet<ExamPaper> ExamPapers => Set<ExamPaper>(); public DbSet<VideoWatch> VideoWatches => Set<VideoWatch>();
    public DbSet<CourseClassification> CourseClassifications => Set<CourseClassification>();
    public DbSet<CourseDirectoryEntry> CourseDirectoryEntries => Set<CourseDirectoryEntry>();
    public DbSet<CourseOrganization> CourseOrganizations => Set<CourseOrganization>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<WatchSession> WatchSessions => Set<WatchSession>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>(); public DbSet<CourseSurveySetting> CourseSurveySettings => Set<CourseSurveySetting>(); public DbSet<SurveyQuestionSet> SurveyQuestionSets => Set<SurveyQuestionSet>();
    public DbSet<MemberAudit> MemberAudits => Set<MemberAudit>();
    public DbSet<Faq> Faqs => Set<Faq>();
    public DbSet<MediaJob> MediaJobs => Set<MediaJob>();
    public DbSet<PlaybackGrant> PlaybackGrants => Set<PlaybackGrant>();
    public DbSet<PipelineAudit> PipelineAudits => Set<PipelineAudit>();
    public DbSet<VideoMaterial> VideoMaterials => Set<VideoMaterial>();
    public DbSet<CourseVideo> CourseVideos => Set<CourseVideo>();
    public DbSet<CatalogFile> CatalogFiles => Set<CatalogFile>();
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<CourseSurveySetting>().HasKey(x=>x.CourseId);
        m.Entity<CourseSurveySetting>().HasOne<Course>().WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<SurveyQuestionSet>().HasIndex(x=>new{x.CourseId,x.Version}).IsUnique().HasFilter(null); // 共用題組 CourseId=null 也要唯一
        m.Entity<SurveyQuestionSet>().HasOne<Course>().WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CourseReminderPreference>().HasKey(x=>new{x.MemberId,x.CourseId});
        m.Entity<CourseReminderPreference>().HasOne<Member>().WithMany().HasForeignKey(x=>x.MemberId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CourseReminderNotice>().HasIndex(x=>new{x.MemberId,x.CourseId,x.StartsAt,x.HoursBefore}).IsUnique();
        m.Entity<CourseReminderNotice>().HasIndex(x=>new{x.MemberId,x.ReadUtc});
        m.Entity<CourseReminderNotice>().Property(x=>x.Title).HasMaxLength(300);
        m.Entity<CourseReminderNotice>().Property(x=>x.Body).HasMaxLength(2000);
        m.Entity<CourseReminderNotice>().Property(x=>x.EmailTo).HasMaxLength(320);
        m.Entity<Enrollment>().Property(x=>x.CertificateRevokeReason).HasMaxLength(500);
        m.Entity<CertificateDelivery>().HasIndex(x=>new{x.MemberId,x.CourseId,x.PassedUtc}).IsUnique().HasFilter("[Kind]='auto'");
        m.Entity<CertificateDelivery>().HasIndex(x=>new{x.Status,x.DueUtc});
        m.Entity<CertificateDelivery>().Property(x=>x.Kind).HasMaxLength(16);
        m.Entity<CertificateDelivery>().Property(x=>x.Status).HasMaxLength(16);
        m.Entity<CertificateDelivery>().Property(x=>x.EmailTo).HasMaxLength(320);
        m.Entity<CertificateDelivery>().Property(x=>x.Error).HasMaxLength(300);
        m.Entity<CourseClassification>().HasKey(x=>x.Key);
        m.Entity<CourseClassification>().Property(x=>x.Key).HasMaxLength(4);
        m.Entity<CourseClassification>().Property(x=>x.Name).HasMaxLength(100);
        m.Entity<CourseDirectoryEntry>().Property(x=>x.Kind).HasMaxLength(20);
        m.Entity<CourseDirectoryEntry>().Property(x=>x.Name).HasMaxLength(100);
        m.Entity<CourseDirectoryEntry>().HasIndex(x=>new{x.Kind,x.Name}).IsUnique();
        m.Entity<CourseOrganization>().HasKey(x=>new{x.CourseId,x.OrganizationId});
        m.Entity<CourseOrganization>().HasOne<Course>().WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CourseOrganization>().HasOne<CourseDirectoryEntry>().WithMany().HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        CatalogModelConfiguration.Configure(m); CourseManagementModel.Configure(m);
        m.Entity<Member>().HasIndex(x => x.Email).IsUnique();
        m.Entity<Member>().Property(x=>x.LoginName).HasMaxLength(80);
        m.Entity<Member>().HasIndex(x=>x.LoginName).IsUnique().HasFilter("[LoginName] IS NOT NULL");
        m.Entity<Member>().Property(x=>x.AdminApprovalStatus).HasMaxLength(20).IsConcurrencyToken();
        m.Entity<Member>().Property(x=>x.AdminApprovedRole).HasMaxLength(40);
        m.Entity<Member>().Property(x=>x.AdminReviewNote).HasMaxLength(500);
        m.Entity<Member>().Property(x=>x.LearnerStatus).HasMaxLength(20).HasDefaultValue(LearnerStatuses.Approved).IsConcurrencyToken();
        m.Entity<Member>().Property(x=>x.LearnerStatusReason).HasMaxLength(500);
        m.Entity<Member>().HasIndex(x=>x.LearnerStatus);
        m.Entity<Enrollment>().HasIndex(x => new { x.MemberId, x.CourseId }).IsUnique();
        m.Entity<SurveyResponse>().HasIndex(x => new { x.MemberId, x.CourseId }).IsUnique();
        m.Entity<ExamQuestion>().HasIndex(x => new { x.CourseId, x.Order }).IsUnique();
        m.Entity<MediaJob>().HasOne(x=>x.Course).WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<MediaJob>().Property(x=>x.State).HasMaxLength(32);
        m.Entity<MediaJob>().Property(x=>x.LeaseToken).HasMaxLength(32);
        m.Entity<MediaJob>().HasIndex(x=>new{x.State,x.NextAttemptUtc});
        m.Entity<PlaybackGrant>().HasKey(x=>x.TokenHash);
        m.Entity<PlaybackGrant>().Property(x=>x.TokenHash).HasMaxLength(64);
        m.Entity<PlaybackGrant>().Property(x=>x.SessionId).HasMaxLength(64);
        m.Entity<PlaybackGrant>().HasOne(x=>x.Media).WithMany().HasForeignKey(x=>x.MediaId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PlaybackGrant>().HasIndex(x=>new{x.UserId,x.SessionId});
        m.Entity<PipelineAudit>().HasIndex(x=>x.CreatedUtc);
    }
}
public sealed class Member
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string CitizenIdEncrypted { get; set; } = "";
    public string County { get; set; } = "";
    public string Organization { get; set; } = "";
    public string TeacherCategory { get; set; } = "";
    public DateTime RegisteredUtc { get; set; } = DateTime.UtcNow;
    public bool EmailVerified { get; set; }
    public string? LoginName { get; set; }
    public string? AdminApprovalStatus { get; set; }
    public string? AdminApprovedRole { get; set; }
    public int? AdminReviewedBy { get; set; }
    public DateTime? AdminReviewedUtc { get; set; }
    public string? AdminReviewNote { get; set; }
    // 學員授權：Pending（待核可）、Approved（已授權）、Rejected（未通過）、Suspended（已停權）。既有帳號遷移為 Approved。
    public string LearnerStatus { get; set; } = LearnerStatuses.Approved;
    public string? LearnerStatusReason { get; set; }
    public int? LearnerStatusBy { get; set; }
    public DateTime? LearnerStatusUtc { get; set; }
}
public static class LearnerStatuses
{
    public const string Pending="Pending", Approved="Approved", Rejected="Rejected", Suspended="Suspended";
}
public static class AdminAccountEligibility
{
    // Human approval is distinct from email verification; legacy accounts retain their previous requirement.
    public static IQueryable<Member> Members(TrainingDb db) => db.Members.Where(m=>
        m.AdminApprovalStatus=="Approved" || (m.AdminApprovalStatus==null && m.EmailVerified));
}
public sealed class Announcement { public int Id { get; set; } public string Title { get; set; } = ""; public string Body { get; set; } = ""; public DateTime PublishedUtc { get; set; } = DateTime.UtcNow; }
public sealed class Course
{
    public int Revision {get;set;}=1; public DateTime UpdatedUtc {get;set;}=DateTime.UtcNow; public DateTime? UnpublishDate {get;set;} public string VideoDescription {get;set;}=""; public bool Archived {get;set;} public int DrawCount {get;set;}=5; public int ExamMinutes {get;set;}=60; public bool ShuffleQuestions {get;set;}=true; public bool ShuffleOptions {get;set;}=true;
    public string? Code {get;set;}
    public int Types {get;set;}=4;
    public decimal Hours {get;set;}
    public string Classroom {get;set;}="N";
    public string Instructor {get;set;}="";
    public int Capacity {get;set;}
    public string? LegacyOrganizer {get;set;}
    public string Organizer {get;set;}="";
    public string Subcategory {get;set;}="";
    public string Tag {get;set;}="";
    public DateTime? PublishDate {get;set;}
    public DateTime? RegistrationDeadline {get;set;}
    public DateTime? StartsAt {get;set;}
    public DateTime? EndsAt {get;set;}
    public int? OwnerId { get; set; }
    public Guid? ActiveMediaId { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationSeconds { get; set; }
    public int RequiredSeconds { get; set; }
    public int PassingScore { get; set; } = 60;
    public string? VideoUrl { get; set; }
    public bool Published { get; set; } = true;
}
public sealed class Enrollment { public int Revision {get;set;}=1; public int? RuleId {get;set;} public DateTime? PassedUtc {get;set;} public int AdjustedSeconds {get;set;} public decimal AwardedHours {get;set;} public DateTime? CertificateRevokedUtc {get;set;} public string? CertificateRevokeReason {get;set;}
    public int Id { get; set; }
    public int MemberId { get; set; }
    public int CourseId { get; set; }
    public DateTime EnrolledUtc { get; set; } = DateTime.UtcNow;
    public string WatchedRangesJson { get; set; } = "[]";
    public int WatchedSeconds { get; set; }
    public int BestScore { get; set; } = -1;
}
public sealed class WatchSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int MemberId { get; set; }
    public int CourseId { get; set; }
    public DateTime LastPingUtc { get; set; } = DateTime.UtcNow;
    public double LastPosition { get; set; }
    public bool HasBaseline { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
public sealed class ExamQuestion { public string Type {get;set;}="single"; public int Score {get;set;}=20; public bool Enabled {get;set;}=true; public bool Deleted {get;set;} public string Explanation {get;set;}=""; public int Version {get;set;}=1;
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int Order { get; set; }
    public string Prompt { get; set; } = "";
    public string OptionsJson { get; set; } = "[]";
    public int CorrectIndex { get; set; }
}
public sealed class ExamAttempt
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public int CourseId { get; set; }
    public int Score { get; set; }
    public DateTime SubmittedUtc { get; set; } = DateTime.UtcNow;
    public string AnswersJson { get; set; } = "[]";
}
public sealed class SurveyResponse { public string AnswersJson { get; set; } = ""; public int FormVersion { get; set; } public int Id { get; set; } public int MemberId { get; set; } public int CourseId { get; set; } public int Rating { get; set; } public string Comment { get; set; } = ""; public DateTime SubmittedUtc { get; set; } = DateTime.UtcNow; }
public sealed class MemberAudit { public int Id { get; set; } public int MemberId { get; set; } public string Field { get; set; } = ""; public string Before { get; set; } = ""; public string After { get; set; } = ""; public DateTime ChangedUtc { get; set; } = DateTime.UtcNow; }
public sealed class Faq { public int Id { get; set; } public string Question { get; set; } = ""; public string Answer { get; set; } = ""; }


