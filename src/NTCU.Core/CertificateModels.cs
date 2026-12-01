namespace NTCUTrainingWeb;

// 研習證明寄送紀錄：Kind=auto（通過後隔日自動寄送，每次通過只建立一筆）或 manual（後台重寄）。
public sealed class CertificateDelivery
{
 public int Id {get;set;}
 public int MemberId {get;set;}
 public int CourseId {get;set;}
 public DateTime PassedUtc {get;set;}
 public string Kind {get;set;}="auto";
 public string Status {get;set;}=CertificateDeliveryStatus.Pending;
 public string EmailTo {get;set;}="";
 public DateTime DueUtc {get;set;}
 public DateTime CreatedUtc {get;set;}
 public DateTime? SentUtc {get;set;}
 public DateTime? LeaseUntilUtc {get;set;}
 public int Attempts {get;set;}
 public string? Error {get;set;}
 public int? RequestedBy {get;set;}
}
public static class CertificateDeliveryStatus
{
 public const string Pending="pending",Sent="sent",Failed="failed",Skipped="skipped",Cancelled="cancelled";
}
