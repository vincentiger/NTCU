namespace NTCUTrainingWeb;

public sealed class CourseReminderPreference
{
 public int CourseId {get;set;}
 public int MemberId {get;set;}
 public bool DayBefore {get;set;}
 public bool ThreeHoursBefore {get;set;}
 public bool Email {get;set;}=true;
 public bool InApp {get;set;}=true;
 public DateTime UpdatedUtc {get;set;}
}
public sealed class CourseReminderNotice
{
 public int Id {get;set;}
 public int MemberId {get;set;}
 public int CourseId {get;set;}
 public DateTime StartsAt {get;set;}
 public int HoursBefore {get;set;}
 public string Title {get;set;}="";
 public string Body {get;set;}="";
 public string EmailTo {get;set;}="";
 public bool InApp {get;set;}
 public bool EmailRequested {get;set;}
 public DateTime CreatedUtc {get;set;}
 public DateTime? ReadUtc {get;set;}
 public DateTime? EmailSentUtc {get;set;}
 public DateTime? LeaseUntilUtc {get;set;}
 public int Attempts {get;set;}
}
