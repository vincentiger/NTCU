using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class CourseClassificationEndpoints
{
 public static void MapCourseClassifications(this RouteGroupBuilder g)
 {
  g.MapGet("/classifications",async(TrainingDb db)=>Results.Ok(await db.CourseClassifications.AsNoTracking().OrderBy(x=>x.Key).ToListAsync()));
  g.MapPost("/classifications",async(ClassificationInput v,TrainingDb db,HttpContext h)=>{
   var name=v.Name?.Trim()??"";var parent=v.ParentCode??"";
   if(name.Length is <1 or >100)return Results.BadRequest(new{error="分類名稱須為 1～100 字。"});
   if(parent!=""&&(parent=="00"||!await db.CourseClassifications.AnyAsync(x=>x.Key==parent&&x.ParentCode=="")))return Results.BadRequest(new{error="請先選擇有效分類。"});
   var rows=await db.CourseClassifications.Where(x=>x.ParentCode==parent).ToListAsync();
   if(rows.Any(x=>x.Name==name&&x.Key!=v.Key))return Results.Conflict(new{error="分類名稱已存在。"});
   var item=string.IsNullOrEmpty(v.Key)?null:rows.FirstOrDefault(x=>x.Key==v.Key);
   if(!string.IsNullOrEmpty(v.Key)&&item==null)return Results.NotFound();
   var before=item?.Name??"";
   if(item==null){var code=parent==""?Enumerable.Range(1,99).Select(x=>x.ToString("00")).FirstOrDefault(x=>rows.All(y=>y.Code!=x)):"ABCDEFGHIJKLMNOPQRSTUVWYZ".Select(x=>x.ToString()).FirstOrDefault(x=>rows.All(y=>y.Code!=x));if(code==null)return Results.BadRequest(new{error="分類代碼已用完。"});item=new(){Code=code,ParentCode=parent,Key=parent==""?code:parent+"_"+code};db.CourseClassifications.Add(item);}
   item.Name=name;
   db.PipelineAudits.Add(PipelineEndpoints.Audit(h,"course.classification",null,item.Key,before,name,"新增或編輯課程分類"));
   try{await db.SaveChangesAsync();}catch(DbUpdateException){return Results.Conflict(new{error="分類已被其他使用者更新，請重新整理。"});}
   return Results.Ok(item);
  });
  g.MapGet("/course-code",async(string categoryCode,string? subcategoryCode,TrainingDb db)=>{
   var result=await Resolve(db,categoryCode,subcategoryCode);return result==null?Results.BadRequest(new{error="分類或次分類無效。"}):Results.Ok(new{code=await NextCode(db,result.Value.Prefix)});
  });
 }
 public static async Task<(string Prefix,string Category,string Subcategory)?> Resolve(TrainingDb db,string category,string? subcategory)
 {
  var sub=string.IsNullOrEmpty(subcategory)?"X":subcategory;
  if(category=="00")return sub=="X"?("NTCU_00_X_","無",""):null;
  var cat=await db.CourseClassifications.FirstOrDefaultAsync(x=>x.Key==category&&x.ParentCode=="");if(cat==null)return null;
  var child=sub=="X"?null:await db.CourseClassifications.FirstOrDefaultAsync(x=>x.ParentCode==category&&x.Code==sub);
  if(sub!="X"&&child==null)return null;
  return ($"NTCU_{category}_{sub}_",cat.Name,child?.Name??"");
 }
 public static async Task<string> NextCode(TrainingDb db,string prefix){var codes=await db.Courses.Where(x=>!x.Archived&&x.Code!=null&&x.Code.StartsWith(prefix)).Select(x=>x.Code!).ToListAsync();var max=codes.Select(x=>int.TryParse(x[prefix.Length..],out var n)?n:0).DefaultIfEmpty(0).Max();return prefix+(max+1).ToString("000");}
}
public sealed record ClassificationInput(string? Key,string? ParentCode,string? Name);
