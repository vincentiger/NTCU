using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public sealed class TrainingDb(DbContextOptions<TrainingDb> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<WatchSession> WatchSessions => Set<WatchSession>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>();
    public DbSet<MemberAudit> MemberAudits => Set<MemberAudit>();
    public DbSet<Faq> Faqs => Set<Faq>();
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Member>().HasIndex(x => x.Email).IsUnique();
        m.Entity<Enrollment>().HasIndex(x => new { x.MemberId, x.CourseId }).IsUnique();
        m.Entity<SurveyResponse>().HasIndex(x => new { x.MemberId, x.CourseId }).IsUnique();
        m.Entity<ExamQuestion>().HasIndex(x => new { x.CourseId, x.Order }).IsUnique();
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
}
public sealed class Announcement { public int Id { get; set; } public string Title { get; set; } = ""; public string Body { get; set; } = ""; public DateTime PublishedUtc { get; set; } = DateTime.UtcNow; }
public sealed class Course
{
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
public sealed class Enrollment
{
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
public sealed class ExamQuestion
{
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
public sealed class SurveyResponse { public int Id { get; set; } public int MemberId { get; set; } public int CourseId { get; set; } public int Rating { get; set; } public string Comment { get; set; } = ""; public DateTime SubmittedUtc { get; set; } = DateTime.UtcNow; }
public sealed class MemberAudit { public int Id { get; set; } public int MemberId { get; set; } public string Field { get; set; } = ""; public string Before { get; set; } = ""; public string After { get; set; } = ""; public DateTime ChangedUtc { get; set; } = DateTime.UtcNow; }
public sealed class Faq { public int Id { get; set; } public string Question { get; set; } = ""; public string Answer { get; set; } = ""; }
