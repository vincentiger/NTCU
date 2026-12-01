using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class CourseNames {
 public static Task<bool> Exists(TrainingDb db,string name,int? except=null){var normalized=name.Trim().ToUpperInvariant();return db.Courses.AnyAsync(x=>!x.Archived&&x.Id!=except&&x.Name.Trim().ToUpper()==normalized);}
}
