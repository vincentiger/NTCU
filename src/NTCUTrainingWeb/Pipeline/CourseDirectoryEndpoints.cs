using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class CourseDirectoryEndpoints {
 public static void MapCourseDirectory(this RouteGroupBuilder g){
  g.MapGet("/directory/{kind}",async(string kind,TrainingDb db)=>Valid(kind)?Results.Ok(await db.CourseDirectoryEntries.Where(x=>x.Kind==kind).OrderBy(x=>x.Name).ToListAsync()):Results.NotFound());
  g.MapPost("/directory/{kind}",async(string kind,DirectoryInput v,TrainingDb db,HttpContext h)=>{
   if(!Valid(kind))return Results.NotFound();var name=v.Name?.Trim()??"";if(name.Length is <1 or >100)return Results.BadRequest(new{error="名稱須為 1～100 字。"});
   if(await db.CourseDirectoryEntries.AnyAsync(x=>x.Kind==kind&&x.Name==name&&x.Id!=v.Id))return Results.Conflict(new{error="名稱已存在。"});
   var entry=v.Id==0?new CourseDirectoryEntry{Kind=kind}:await db.CourseDirectoryEntries.FirstOrDefaultAsync(x=>x.Id==v.Id&&x.Kind==kind);if(entry==null)return Results.NotFound();
   var before=entry.Name;entry.Name=name;if(v.Id==0)db.CourseDirectoryEntries.Add(entry);
   await using var tx=await db.Database.BeginTransactionAsync();try{await db.SaveChangesAsync();}catch(DbUpdateException){return Results.Conflict(new{error="資料已被其他使用者新增，請重新整理。"});}
   db.PipelineAudits.Add(PipelineEndpoints.Audit(h,"directory."+kind,null,entry.Id.ToString(),before,name,"新增或編輯共用資料"));await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(entry);
  });
 }
 static bool Valid(string kind)=>kind is "teachers" or "organizations" or "tags";
 public static async Task SetOrganizations(TrainingDb db,Course course,int[]? ids){
  if(ids==null)return;
  if(ids.Length>10||ids.Distinct().Count()!=ids.Length)throw new ArgumentException("最多選擇 10 個不同主辦單位。");
  var rows=await db.CourseDirectoryEntries.Where(x=>ids.Contains(x.Id)&&x.Kind=="organizations").OrderBy(x=>x.Id).ToListAsync();
  if(rows.Count!=ids.Length)throw new ArgumentException("選取的主辦單位不存在。");
  course.LegacyOrganizer=course.Organizer;var names=string.Join("、",new[]{course.LegacyOrganizer}.Concat(rows.Select(x=>x.Name)).Where(x=>!string.IsNullOrWhiteSpace(x)));if(names.Length>200)throw new ArgumentException("主辦單位名稱合計不可超過 200 字。");
  var old=await db.CourseOrganizations.Where(x=>x.CourseId==course.Id).ToListAsync();db.CourseOrganizations.RemoveRange(old.Where(x=>!ids.Contains(x.OrganizationId)));
  foreach(var row in rows)if(old.All(x=>x.OrganizationId!=row.Id))db.CourseOrganizations.Add(new(){CourseId=course.Id,OrganizationId=row.Id});course.Organizer=names;
 }
}
public sealed record DirectoryInput(int Id,string? Name);
