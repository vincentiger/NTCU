using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;

[Flags] public enum CourseTypes { InPerson=1, Live=2, Recorded=4 }
public sealed class VideoMaterial
{
    public int Id {get;set;}
    public string ExternalUrl {get;set;}=""; public int OwnerId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string Description {get;set;}="";
    public string Source {get;set;}="";
    public decimal Hours {get;set;}
    public string Category {get;set;}="";
    public string Subcategory {get;set;}="";
    public string Tag {get;set;}="";
    public string PlaybackScope {get;set;}="AssignedCourses";
    public bool RequireWatch {get;set;}=true;
    public bool RequireExam {get;set;}
    public DateTime? PublicationDate {get;set;}
    public DateTime? AvailableFrom {get;set;}
    public DateTime? AvailableUntil {get;set;}
    public Guid? ActiveMediaId {get;set;}
    public int DurationSeconds {get;set;}
}
public sealed class CourseVideo
{
    public bool AllChapters {get;set;}
    public List<CourseVideoChapter> Chapters {get;set;}=[];
    public int? ChapterId {get;set;} public bool Published {get;set;}=true; public DateTime? AvailableFrom {get;set;} public DateTime? AvailableUntil {get;set;} public string Subtitle {get;set;}="";
    public Guid AccessKey {get;set;}=Guid.NewGuid();
    public int CourseId {get;set;}
    public Course Course {get;set;}=null!;
    public int VideoId {get;set;}
    public VideoMaterial Video {get;set;}=null!;
    public int Order {get;set;}
}
public sealed class CourseVideoChapter { public int CourseId {get;set;} public int VideoId {get;set;} public int ChapterId {get;set;} }
public sealed class CatalogFile
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public int? CourseId {get;set;}
    public int? VideoId {get;set;}
    public string Kind {get;set;}="cover";
    public string Name {get;set;}="";
    public string ContentType {get;set;}="";
    public byte[] Content {get;set;}=[];
    public bool Downloadable {get;set;}=true;
}
public static class CatalogModelConfiguration
{
    public static void Configure(ModelBuilder m)
    {
        m.Entity<Course>().Property(x=>x.Code).HasMaxLength(40);
        m.Entity<Course>().HasIndex(x=>x.Code).IsUnique().HasFilter("[Code] IS NOT NULL AND [Archived] = 0");
        m.Entity<Course>().Property(x=>x.Hours).HasPrecision(8,2);
        m.Entity<VideoMaterial>().Property(x=>x.Code).HasMaxLength(40);
        m.Entity<VideoMaterial>().HasIndex(x=>x.Code).IsUnique();
        m.Entity<VideoMaterial>().Property(x=>x.Hours).HasPrecision(8,2);
        m.Entity<CourseVideoChapter>().HasKey(x=>new{x.CourseId,x.VideoId,x.ChapterId});
        m.Entity<CourseVideoChapter>().HasOne<CourseVideo>().WithMany(x=>x.Chapters).HasForeignKey(x=>new{x.CourseId,x.VideoId}).OnDelete(DeleteBehavior.Cascade);
        m.Entity<CourseVideoChapter>().HasOne<CourseChapter>().WithMany().HasForeignKey(x=>x.ChapterId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CourseVideo>().HasKey(x=>new{x.CourseId,x.VideoId});
        m.Entity<CourseVideo>().HasOne(x=>x.Course).WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CourseVideo>().HasOne(x=>x.Video).WithMany().HasForeignKey(x=>x.VideoId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<MediaJob>().HasOne(x=>x.Video).WithMany().HasForeignKey(x=>x.VideoId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CatalogFile>().HasOne<Course>().WithMany().HasForeignKey(x=>x.CourseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CatalogFile>().HasOne<VideoMaterial>().WithMany().HasForeignKey(x=>x.VideoId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CatalogFile>().HasIndex(x=>new{x.CourseId,x.Kind}).IsUnique().HasFilter("[CourseId] IS NOT NULL");
        m.Entity<CatalogFile>().HasIndex(x=>new{x.VideoId,x.Kind}).IsUnique().HasFilter("[VideoId] IS NOT NULL");
    }
}

