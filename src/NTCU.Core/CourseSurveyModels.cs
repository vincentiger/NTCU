namespace NTCUTrainingWeb;

/// <summary>課程滿意度問卷開關。無資料列視為啟用，維持既有課程行為。</summary>
public sealed class CourseSurveySetting
{
 public int CourseId {get;set;}
 public bool Enabled {get;set;}=true;
 public DateTime UpdatedUtc {get;set;}=DateTime.UtcNow;
 public int? UpdatedBy {get;set;}
}

/// <summary>問卷題目組（版本化、不可變）。CourseId 為 null 表示共用題目；每次發布新增一個版本，舊填答保留其當時版本。</summary>
public sealed class SurveyQuestionSet
{
 public int Id {get;set;}
 public int? CourseId {get;set;}
 public int Version {get;set;}
 public string QuestionsJson {get;set;}="[]";
 public DateTime CreatedUtc {get;set;}=DateTime.UtcNow;
 public int? CreatedBy {get;set;}
}
