using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace NTCUTrainingWeb;

public sealed class MediaJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? VideoId {get;set;}
    public VideoMaterial? Video {get;set;}
    public int UploadedBy { get; set; }
    public string OriginalName { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    public string State { get; set; } = "Queued";
    public int Attempts { get; set; }
    public int Failures { get; set; }
    public string? LeaseToken { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public DateTime NextAttemptUtc { get; set; } = DateTime.UtcNow;
    public string? OutputVersion { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
public sealed class PlaybackGrant
{
    public bool IsLearner {get;set;} public Guid? RelationKey {get;set;}
    public int? CourseId {get;set;}
    public int? VideoId {get;set;}
    public string TokenHash { get; set; } = "";
    public Guid MediaId { get; set; }
    public MediaJob Media { get; set; } = null!;
    public int UserId { get; set; }
    public string SessionId { get; set; } = "";
    public string OutputVersion { get; set; } = "";
    public DateTime ExpiresUtc { get; set; }
    public bool Revoked { get; set; }
}
public sealed class PipelineAudit
{
    public long Id { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int? ActorId { get; set; }
    public string Action { get; set; } = "";
    public int? CourseId { get; set; }
    public string Target { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Result { get; set; } = "success";
    public string SourceIp { get; set; } = "";
    public string CorrelationId { get; set; } = "";
}
public static class PipelineDatabase
{
    public static void Configure(DbContextOptionsBuilder options, IConfiguration config)
    {
        var connection=config["Database:ConnectionString"] ?? throw new InvalidOperationException("Database connection is required.");
        if(string.Equals(config["Database:Provider"],"Sqlite",StringComparison.OrdinalIgnoreCase)) options.UseSqlite(connection);
        else options.UseSqlServer(connection, sql=>sql.UseCompatibilityLevel(160));
    }
}
public sealed class MediaStorage(IConfiguration config)
{
    public string Root { get; } = Path.GetFullPath(config["Media:StorageRoot"] ?? Path.Combine(AppContext.BaseDirectory,"App_Data","media"));
    public string Source(Guid id) => Path.Combine(Root,"source",id.ToString("N")+".upload");
    public string Output(Guid id,string version)
    {
        if(!Guid.TryParseExact(version,"N",out _))throw new ArgumentException("Invalid output version");
        return Path.Combine(Root,"hls",id.ToString("N"),version);
    }
}
public static class GrantTokens
{
    public static string New() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
    public static bool ValidFormat(string? token) => token is {Length:64} && token.All(Uri.IsHexDigit);
}

