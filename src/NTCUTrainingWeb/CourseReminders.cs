using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public static class CourseReminders
{
 public static void MapCourseReminders(this WebApplication app)
 {
  var group=app.MapGroup("/api/reminders").RequireAuthorization();
  group.MapGet("",async(int? courseId,HttpContext http,TrainingDb db,MailService mail)=>{
   var id=int.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
   var now=DateTime.UtcNow;
   var courses=await (from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id where e.MemberId==id&&c.Published&&!c.Archived&&c.StartsAt>now.AddHours(8)&&(c.PublishDate==null||c.PublishDate<=now)&&(c.UnpublishDate==null||c.UnpublishDate.Value.AddDays(1)>now) orderby c.StartsAt select new{c.Id,c.Code,c.Name,c.StartsAt}).ToListAsync();
   if(courseId.HasValue&&!courses.Any(c=>c.Id==courseId.Value))return Results.BadRequest(new{error="請選擇已選修且尚未開始的課程。"});
   var prefs=courseId.HasValue?await db.CourseReminderPreferences.FindAsync(id,courseId.Value):null;
   prefs??=new CourseReminderPreference{MemberId=id,CourseId=courseId??0};
   var notices=await db.CourseReminderNotices.Where(x=>x.MemberId==id&&x.InApp&&x.ReadUtc==null
    &&db.Courses.Any(c=>c.Id==x.CourseId&&c.Published&&!c.Archived&&c.StartsAt==x.StartsAt)
    &&db.Enrollments.Any(e=>e.CourseId==x.CourseId&&e.MemberId==id)).OrderByDescending(x=>x.Id).Take(20)
    .Select(x=>new{x.Id,x.CourseId,x.Title,x.Body,x.StartsAt}).ToListAsync();
   return Results.Ok(new{courses,preferences=prefs,emailConfigured=mail.IsConfigured,notices});
  });
  group.MapPost("",async(ReminderInput input,HttpContext http,TrainingDb db)=>{
   if((input.DayBefore||input.ThreeHoursBefore)&&!input.Email&&!input.InApp)return Results.BadRequest(new{error="請至少選擇一種通知方式。"});
   var id=int.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
   var now=DateTime.UtcNow;
   if(input.CourseId<=0||!await db.Enrollments.AnyAsync(e=>e.MemberId==id&&e.CourseId==input.CourseId&&db.Courses.Any(c=>c.Id==e.CourseId&&c.Published&&!c.Archived&&c.StartsAt>now.AddHours(8)&&(c.PublishDate==null||c.PublishDate<=now)&&(c.UnpublishDate==null||c.UnpublishDate.Value.AddDays(1)>now))))return Results.BadRequest(new{error="請先選擇已選修且尚未開始的課程。"});
   var p=await db.CourseReminderPreferences.FindAsync(id,input.CourseId);
   if(p==null){p=new(){MemberId=id,CourseId=input.CourseId};db.Add(p);}
   p.DayBefore=input.DayBefore;p.ThreeHoursBefore=input.ThreeHoursBefore;p.Email=input.Email;p.InApp=input.InApp;p.UpdatedUtc=DateTime.UtcNow;
   await db.SaveChangesAsync();return Results.Ok(new{message="提醒設定已儲存。"});
  });
  group.MapPost("/{id:int}/read",async(int id,HttpContext http,TrainingDb db)=>{
   var member=int.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
   var count=await db.CourseReminderNotices.Where(x=>x.Id==id&&x.MemberId==member&&x.InApp).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.ReadUtc,DateTime.UtcNow));
   return count==1?Results.Ok():Results.NotFound();
  });
 }
 public sealed record ReminderInput(bool DayBefore,bool ThreeHoursBefore,bool Email,bool InApp,int CourseId=0);
 // Course form datetime-local values are stored as Taiwan wall-clock time.
 public static async Task GenerateAsync(TrainingDb db,DateTime utc)
 {
  var local=utc.AddHours(8);
  var candidates=await (from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id
   join p in db.CourseReminderPreferences on new{e.MemberId,e.CourseId} equals new{p.MemberId,p.CourseId}
   join m in db.Members on e.MemberId equals m.Id
   where c.Published&&!c.Archived&&c.StartsAt>local&&c.StartsAt<=local.AddDays(1)
    &&(c.PublishDate==null||c.PublishDate<=utc)&&(c.UnpublishDate==null||c.UnpublishDate.Value.AddDays(1)>utc)
    &&(p.DayBefore||p.ThreeHoursBefore)&&(p.InApp||p.Email)
   select new{c.Id,c.Name,c.StartsAt,e.MemberId,Preference=p,Member=m}).ToListAsync();
  foreach(var c in candidates)foreach(var hours in new[]{24,3}){
   var p=c.Preference;if(hours==24?!p.DayBefore:!p.ThreeHoursBefore)continue;
   var due=c.StartsAt!.Value.AddHours(-8-hours);
   // Do not create old reminders after someone enables the preference late.
   if(due>utc||due<utc.AddMinutes(-10)||due<p.UpdatedUtc)continue;
   if(await db.CourseReminderNotices.AnyAsync(x=>x.MemberId==c.MemberId&&x.CourseId==c.Id&&x.StartsAt==c.StartsAt&&x.HoursBefore==hours))continue;
   var notice=new CourseReminderNotice{MemberId=c.MemberId,CourseId=c.Id,StartsAt=c.StartsAt.Value,HoursBefore=hours,
    Title=$"課程開放提醒：{c.Name}",Body=$"您選修的「{c.Name}」將於 {c.StartsAt:yyyy/MM/dd HH:mm}（台灣時間）開放。這是開放前 {hours} 小時的提醒，請登入平台查看課程。",
    EmailTo=c.Member.Email,InApp=p.InApp,EmailRequested=p.Email&&c.Member.EmailVerified,CreatedUtc=utc};
   db.Add(notice);
   try{await db.SaveChangesAsync();}catch(DbUpdateException){db.Entry(notice).State=EntityState.Detached;if(!await db.CourseReminderNotices.AnyAsync(x=>x.MemberId==c.MemberId&&x.CourseId==c.Id&&x.StartsAt==c.StartsAt&&x.HoursBefore==hours))throw;}
  }
 }
 public static async Task SendEmailsAsync(TrainingDb db,MailService mail,DateTime utc)
 {
  if(!mail.IsConfigured)return;
  var rows=await db.CourseReminderNotices.AsNoTracking().Where(x=>x.EmailRequested&&x.EmailSentUtc==null&&x.Attempts<3&&x.CreatedUtc>utc.AddHours(-12)&&(x.LeaseUntilUtc==null||x.LeaseUntilUtc<utc)).Take(50).ToListAsync();
  foreach(var n in rows){
   var valid=await (from c in db.Courses join e in db.Enrollments on c.Id equals e.CourseId
    join p in db.CourseReminderPreferences on new{e.MemberId,e.CourseId} equals new{p.MemberId,p.CourseId}
    join m in db.Members on e.MemberId equals m.Id
    where c.Id==n.CourseId&&e.MemberId==n.MemberId&&c.Published&&!c.Archived&&c.StartsAt==n.StartsAt&&c.StartsAt>utc.AddHours(8)
     &&(c.PublishDate==null||c.PublishDate<=utc)&&(c.UnpublishDate==null||c.UnpublishDate.Value.AddDays(1)>utc)
     &&p.Email&&(n.HoursBefore==24?p.DayBefore:p.ThreeHoursBefore)&&m.EmailVerified&&m.Email==n.EmailTo
    select c.Id).AnyAsync();
   if(!valid)continue;
   var lease=utc.AddMinutes(5);
   var claimed=await db.CourseReminderNotices.Where(x=>x.Id==n.Id&&x.EmailSentUtc==null&&x.Attempts<3&&(x.LeaseUntilUtc==null||x.LeaseUntilUtc<utc))
    .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtc,lease).SetProperty(x=>x.Attempts,x=>x.Attempts+1));
   if(claimed!=1)continue;
   try{await mail.SendAsync(n.EmailTo,n.Title,n.Body,$"course-reminder/{n.Id}");await db.CourseReminderNotices.Where(x=>x.Id==n.Id&&x.LeaseUntilUtc==lease).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.EmailSentUtc,utc));}
   catch(MailDeliveryException){/* Retry after lease expiry, at most three attempts. */}
  }
 }
}
public sealed class CourseReminderService(IServiceScopeFactory scopes,IConfiguration config,ILogger<CourseReminderService> log):BackgroundService
{
 protected override async Task ExecuteAsync(CancellationToken ct){
  if(!config.GetValue("Reminders:Enabled",true))return;
  while(!ct.IsCancellationRequested){
   try{using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var now=DateTime.UtcNow;await CourseReminders.GenerateAsync(db,now);await CourseReminders.SendEmailsAsync(db,scope.ServiceProvider.GetRequiredService<MailService>(),now);}
   catch(Exception e)when(!ct.IsCancellationRequested){log.LogError(e,"Course reminder scan failed");}
   try{await Task.Delay(TimeSpan.FromMinutes(1),ct);}catch(OperationCanceledException){break;}
  }
 }
}
