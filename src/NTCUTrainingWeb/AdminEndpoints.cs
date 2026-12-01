using Microsoft.AspNetCore.Authentication;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public static class AdminEndpoints
{
    private static readonly SemaphoreSlim ScheduleLock = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin");
        admin.AddEndpointFilter(async (context,next) =>
        {
            var http=context.HttpContext;
            var required=AdminSecurity.PermissionFor(http.Request.Path.Value??"",http.Request.Method);
            var denial=await AdminSecurity.Check(http,required);
            if(denial is not null)return denial;
            var auth=await http.AuthenticateAsync(AdminSecurity.Scheme);
            if(auth.Principal is not null)http.User=auth.Principal;
            if(required=="roles.manage" && !await AdminRegistration.IsSuperAdmin(http))
                return Results.Json(new{error="僅超級管理者可管理角色與權限。"},statusCode:403);
            return await next(context);
        });

        CourseSurveys.MapAdmin(admin);
        LearnerAccounts.MapAdmin(admin);
        Certificates.MapAdmin(admin);
        AuditLogs.MapAdmin(admin);
        LearnerRecords.MapAdmin(admin);
        admin.MapGet("/roles",async (AdminRoleStore roles)=>Results.Ok(await roles.ListRoles()));
        admin.MapGet("/assignments",async (AdminRoleStore roles)=>Results.Ok(await roles.ListAssignments()));
        admin.MapPost("/roles",async (RoleUpdateInput input,AdminRoleStore roles,HttpContext http)=>{
            try {await roles.UpdateRole(input);}catch(ArgumentException ex){return Results.BadRequest(new {error=ex.Message});}
            await Audit(http,"角色權限維護",input.Role);return Results.Ok(new {message="角色權限已更新"});
        });
        admin.MapPost("/assignments",async (AssignRolesInput input,AdminRoleStore roles,TrainingDb db,HttpContext http)=>{
            var applicant=await db.Members.FirstOrDefaultAsync(x=>x.Id==input.MemberId && x.AdminApprovalStatus!=null);
            if(applicant is not null){
                if(applicant.AdminApprovalStatus!="Approved")return Results.Conflict(new{error="請先透過註冊審核處理此申請。"});
                if(input.Roles is not {Length:1} || !AdminRegistration.AssignableRoles.Contains(input.Roles[0]))return Results.BadRequest(new{error="已核准申請帳號須指定一個一般工作角色。"});
                var before=applicant.AdminApprovedRole;applicant.AdminApprovedRole=input.Roles[0];
                db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"registration.role_updated",null,input.MemberId.ToString(),before??"",input.Roles[0],"超級管理者調整工作角色"));
                await db.SaveChangesAsync();return Results.Ok(new{message="帳號角色已更新"});
            }
            if(!await db.Members.AnyAsync(x=>x.Id==input.MemberId && x.EmailVerified))return Results.BadRequest(new {error="目標帳號不存在或尚未驗證Email"});
            try {await roles.Assign(input);}catch(ArgumentException ex){return Results.BadRequest(new {error=ex.Message});}
            await Audit(http,"管理員角色指派",$"memberId={input.MemberId}");return Results.Ok(new {message="帳號角色已更新"});
        });
        admin.MapGet("/overview", async (TrainingDb db) => Results.Ok(new {
            courses = await db.Courses.CountAsync(), published = await db.Courses.CountAsync(x=>x.Published),
            members = await db.Members.CountAsync(), enrollments = await db.Enrollments.CountAsync(),
            watchedSeconds = await db.Enrollments.SumAsync(x=>(long)x.WatchedSeconds),
            exams = await db.ExamAttempts.CountAsync(),
            completed = await (from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id
                where e.WatchedSeconds>=c.RequiredSeconds && e.BestScore>=c.PassingScore select e.Id).CountAsync()
        }));
        admin.MapGet("/courses", async (TrainingDb db) => await db.Courses.AsNoTracking().Where(x=>x.OwnerId==null).OrderBy(x=>x.Id)
            .Select(x=>new {x.Id,x.Name,x.Category,x.Description,x.DurationSeconds,x.RequiredSeconds,x.PassingScore,x.VideoUrl,x.Published}).ToListAsync());
        admin.MapPost("/courses", async (CourseInput req, TrainingDb db, HttpContext http) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length>150 || req.Category?.Length>80 || req.Description?.Length>3000 ||
                req.DurationSeconds<1 || req.RequiredSeconds<1 || req.RequiredSeconds>req.DurationSeconds || req.PassingScore is <0 or >100 ||
                (req.VideoUrl is not null && (req.VideoUrl.Length>300 || !(req.VideoUrl.StartsWith("/media/") || req.VideoUrl.StartsWith("/hls/")))))
                return Results.BadRequest(new {error="課程資料無效：請檢查名稱、影片長度、觀看門檻與成績門檻。影片路徑限 /media/ 或 /hls/。"});
            Course? course = req.Id>0 ? await db.Courses.FindAsync(req.Id) : null;
            if(course?.OwnerId is not null) return Results.Conflict(new {error="此課程由新版影音流程管理，不能使用舊版介面覆寫。"});
            if (req.Id>0 && course is null) return Results.NotFound();
            if(course is null) { course=new Course();db.Courses.Add(course); }
            course.Name=req.Name.Trim();course.Category=(req.Category??"").Trim();course.Description=(req.Description??"").Trim();
            course.DurationSeconds=req.DurationSeconds;course.RequiredSeconds=req.RequiredSeconds;course.PassingScore=req.PassingScore;
            course.VideoUrl=string.IsNullOrWhiteSpace(req.VideoUrl)?null:req.VideoUrl.Trim();course.Published=req.Published;
            await db.SaveChangesAsync(); await Audit(http,"課程維護",$"courseId={course.Id}");
            return Results.Ok(new {course.Id,message="課程已儲存。"});
        });

        admin.MapGet("/schedules", (IWebHostEnvironment env) => ReadSchedules(env));
        admin.MapPost("/schedules", async (List<CourseScheduleInput> items, IWebHostEnvironment env, TrainingDb db, HttpContext http) =>
        {
            if(items.Count>1000 || items.GroupBy(x=>x.CourseId).Any(g=>g.Count()>1))return Results.BadRequest(new {error="排程不可重複，且最多 1000 筆。"});
            var ids=await db.Courses.Select(x=>x.Id).ToListAsync();
            foreach(var row in items) {
                if(!ids.Contains(row.CourseId) || !DateOnly.TryParseExact(row.OpenDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var start) ||
                   !DateOnly.TryParseExact(row.CloseDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var end) || end<start)
                    return Results.BadRequest(new {error="課程 ID 或日期無效，結束日期不得早於開始日期。"});
            }
            string file=Path.Combine(env.ContentRootPath,"App_Data","course-schedules.json");
            await ScheduleLock.WaitAsync();
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(items.OrderBy(x=>x.CourseId),JsonOptions),Encoding.UTF8);
                File.Move(temp,file,true);
            } finally { ScheduleLock.Release(); }
            await Audit(http,"排程維護",$"count={items.Count}");
            return Results.Ok(new {message="行事曆排程已更新，前台重新整理後生效。"});
        });

        // q（選填）：以姓名、Email、單位、縣市搜尋；另附選課數與完成數（舊版公開課程與已上架課程）。超級管理者不列出。
        admin.MapGet("/members", async (string? q,TrainingDb db,AdminRoleStore roles,IConfiguration config) => {
            var (staff,systemAdmins)=await roles.AssignedMemberIds();
            var bootstrap=AdminSecurity.BootstrapEmail(config);
            var query=db.Members.AsNoTracking().Where(x=>!systemAdmins.Contains(x.Id));
            if(!string.IsNullOrWhiteSpace(bootstrap))query=query.Where(x=>x.Email!=bootstrap);
            q=q?.Trim();
            if(!string.IsNullOrEmpty(q)){if(q.Length>100)q=q[..100];query=query.Where(x=>x.Name.Contains(q)||x.Email.Contains(q)||x.Organization.Contains(q)||x.County.Contains(q));}
            return await query.OrderByDescending(x=>x.RegisteredUtc)
                .Select(x=>new {x.Id,x.Name,x.Email,x.County,x.Organization,x.TeacherCategory,x.EmailVerified,x.RegisteredUtc,AdminAccount=x.AdminApprovalStatus!=null||staff.Contains(x.Id),x.LearnerStatus,x.LearnerStatusReason,x.LearnerStatusUtc,
                    Enrolled=(from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id where e.MemberId==x.Id&&(c.OwnerId==null||c.Published) select e).Count(),
                    Completed=(from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id where e.MemberId==x.Id&&(c.OwnerId==null||c.Published)&&(e.PassedUtc!=null||e.WatchedSeconds>=c.RequiredSeconds&&e.BestScore>=c.PassingScore) select e).Count()})
                .Take(500).ToListAsync();
        });
        // memberId（選填）：只列出該學員的選課紀錄（舊版公開課程與已上架課程；未上架的私人課程不列出）。
        admin.MapGet("/learning", async (int? memberId,TrainingDb db) => await (from e in db.Enrollments.AsNoTracking()
            join c in db.Courses on e.CourseId equals c.Id join m in db.Members on e.MemberId equals m.Id
            where (c.OwnerId==null||c.Published) && (memberId==null||e.MemberId==memberId) orderby e.EnrolledUtc descending select new {e.Id,Member=m.Name,Course=c.Name,e.WatchedSeconds,c.RequiredSeconds,e.BestScore,c.PassingScore,e.EnrolledUtc,
                Completed=e.PassedUtc!=null || e.WatchedSeconds>=c.RequiredSeconds && e.BestScore>=c.PassingScore,e.MemberId,e.CourseId,c.Code,c.StartsAt,c.EndsAt,e.PassedUtc,e.AwardedHours,CourseHours=c.Hours}).Take(1000).ToListAsync());
        admin.MapGet("/questions", async (TrainingDb db) => await db.ExamQuestions.AsNoTracking().Where(q=>db.Courses.Any(c=>c.Id==q.CourseId&&c.OwnerId==null)).OrderBy(x=>x.CourseId).ThenBy(x=>x.Order).ToListAsync());
        admin.MapPost("/questions", async (QuestionInput req, TrainingDb db, HttpContext http) =>
        {
            if(req.CourseId<1 || !await db.Courses.AnyAsync(x=>x.Id==req.CourseId&&x.OwnerId==null) || string.IsNullOrWhiteSpace(req.Prompt) || req.Prompt.Length>1000 ||
               req.Order<1 || req.Options is null || req.Options.Length<2 || req.Options.Length>6 || req.Options.Any(x=>string.IsNullOrWhiteSpace(x) || x.Length>500) ||
               req.CorrectIndex<0 || req.CorrectIndex>=req.Options.Length) return Results.BadRequest(new {error="題庫欄位不完整，請提供 2～6 個選項及有效正解索引。"});
            bool used=await db.ExamQuestions.AnyAsync(x=>x.CourseId==req.CourseId && x.Order==req.Order && x.Id!=req.Id);
            if(used)return Results.BadRequest(new {error="同一課程的題目排序不可重複。"});
            var q=req.Id>0?await db.ExamQuestions.FindAsync(req.Id):null;
            if(req.Id>0 && (q is null||!await db.Courses.AnyAsync(x=>x.Id==q.CourseId&&x.OwnerId==null)))return Results.NotFound();
            if(q is null){q=new ExamQuestion();db.ExamQuestions.Add(q);}
            q.CourseId=req.CourseId;q.Order=req.Order;q.Prompt=req.Prompt.Trim();q.OptionsJson=JsonSerializer.Serialize(req.Options);q.CorrectIndex=req.CorrectIndex;
            await db.SaveChangesAsync();await Audit(http,"題庫維護",$"questionId={q.Id}");return Results.Ok(new {q.Id,message="題庫已儲存。"});
        });
        admin.MapGet("/announcements", async (TrainingDb db) => await db.Announcements.AsNoTracking().OrderByDescending(x=>x.PublishedUtc).ToListAsync());
        admin.MapPost("/announcements", async (AnnouncementInput req, TrainingDb db, HttpContext http) =>
        {
            if(string.IsNullOrWhiteSpace(req.Title)||req.Title.Length>200||string.IsNullOrWhiteSpace(req.Body)||req.Body.Length>10000)
                return Results.BadRequest(new {error="請填寫標題（200 字內）與內文（10000 字內）。"});
            var item=req.Id>0?await db.Announcements.FindAsync(req.Id):null;
            if(req.Id>0&&item is null)return Results.NotFound();
            if(item is null){item=new Announcement();db.Announcements.Add(item);}
            item.Title=req.Title.Trim();item.Body=req.Body.Trim();
            await db.SaveChangesAsync();await Audit(http,"公告維護",$"announcementId={item.Id}");return Results.Ok(new {item.Id,message="公告已儲存。"});
        });
        admin.MapGet("/faqs", async (TrainingDb db) => await db.Faqs.AsNoTracking().OrderBy(x=>x.Id).ToListAsync());
        admin.MapPost("/faqs", async (FaqInput req, TrainingDb db, HttpContext http) =>
        {
            if(string.IsNullOrWhiteSpace(req.Question)||req.Question.Length>300||string.IsNullOrWhiteSpace(req.Answer)||req.Answer.Length>5000)
                return Results.BadRequest(new {error="請填寫問題（300 字內）與回答（5000 字內）。"});
            var item=req.Id>0?await db.Faqs.FindAsync(req.Id):null;
            if(req.Id>0&&item is null)return Results.NotFound();
            if(item is null){item=new Faq();db.Faqs.Add(item);}
            item.Question=req.Question.Trim();item.Answer=req.Answer.Trim();await db.SaveChangesAsync();
            await Audit(http,"FAQ維護",$"faqId={item.Id}");return Results.Ok(new {item.Id,message="問答已儲存。"});
        });
        admin.MapGet("/surveys",async (TrainingDb db) => await (from s in db.SurveyResponses.AsNoTracking()
            join m in db.Members on s.MemberId equals m.Id join c in db.Courses on s.CourseId equals c.Id
            orderby s.SubmittedUtc descending select new {Member=m.Name,Course=c.Name,s.Rating,s.Comment,s.SubmittedUtc}).Take(500).ToListAsync());
        admin.MapGet("/attempts",async (TrainingDb db) => await (from a in db.ExamAttempts.AsNoTracking()
            join m in db.Members on a.MemberId equals m.Id join c in db.Courses on a.CourseId equals c.Id
            orderby a.SubmittedUtc descending select new {Member=m.Name,Course=c.Name,a.Score,a.SubmittedUtc}).Take(500).ToListAsync());
        admin.MapGet("/audit", (IWebHostEnvironment env) => {
            string file=Path.Combine(env.ContentRootPath,"App_Data","admin-actions.jsonl");
            if(!File.Exists(file))return Results.Ok(Array.Empty<object>());
            var lines=File.ReadLines(file).TakeLast(200).Reverse().ToArray();return Results.Ok(lines.Select(x=>JsonSerializer.Deserialize<JsonElement>(x)).ToArray());
        });
        admin.MapGet("/reports/learning.csv", async (TrainingDb db) => {
            var rows=await (from e in db.Enrollments.AsNoTracking() join c in db.Courses on e.CourseId equals c.Id
                join m in db.Members on e.MemberId equals m.Id where c.OwnerId==null orderby e.Id select new {m.Name,m.County,m.Organization,Course=c.Name,e.WatchedSeconds,c.RequiredSeconds,e.BestScore,c.PassingScore}).ToListAsync();
            var csv=new StringBuilder("\uFEFF學員,縣市,服務單位,課程,有效觀看秒數,應觀看秒數,最高成績,及格門檻,完成狀態\r\n");
            foreach(var x in rows) csv.AppendJoin(',',Csv(x.Name),Csv(x.County),Csv(x.Organization),Csv(x.Course),x.WatchedSeconds,x.RequiredSeconds,x.BestScore,x.PassingScore,
                Csv(x.WatchedSeconds>=x.RequiredSeconds&&x.BestScore>=x.PassingScore?"已完成":"未完成")).Append("\r\n");
            return Results.File(Encoding.UTF8.GetBytes(csv.ToString()),"text/csv; charset=utf-8","learning-report.csv");
        });
    }
    private static object ReadSchedules(IWebHostEnvironment env) {
        string file=Path.Combine(env.ContentRootPath,"App_Data","course-schedules.json");
        if(!File.Exists(file))return Array.Empty<object>();
        try { return JsonSerializer.Deserialize<List<CourseScheduleInput>>(File.ReadAllText(file),JsonOptions) ?? new(); }
        catch(JsonException) { return Array.Empty<object>(); }
    }
    private static string Csv(string? value) {
        var s=(value??"").TrimStart();
        if(s.Length>0 && "=+-@\t\r".Contains(s[0]))s="'"+s;
        return "\""+s.Replace("\"","\"\"")+"\"";
    }
    internal static async Task Audit(HttpContext http,string action,string target) {
        var env=http.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var file=Path.Combine(env.ContentRootPath,"App_Data","admin-actions.jsonl");
        var entry=JsonSerializer.Serialize(new {time=DateTime.UtcNow,memberId=http.User.FindFirstValue(ClaimTypes.NameIdentifier),action,target});
        await File.AppendAllTextAsync(file,entry+Environment.NewLine);
        // 同步寫入資料庫稽核表，讓「循跡紀錄查詢」能一併查到公告、問答、題庫等舊模組的操作。
        // 使用獨立 scope，避免連帶儲存呼叫端尚未提交的變更。
        using var scope=http.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,action,null,target,"","",""));
        await db.SaveChangesAsync();
    }
}
public sealed record CourseInput(int Id,string Name,string? Category,string? Description,int DurationSeconds,int RequiredSeconds,int PassingScore,string? VideoUrl,bool Published);
public sealed record CourseScheduleInput(int CourseId,string OpenDate,string CloseDate);
public sealed record QuestionInput(int Id,int CourseId,int Order,string Prompt,string[] Options,int CorrectIndex);
public sealed record AnnouncementInput(int Id,string Title,string Body);
public sealed record FaqInput(int Id,string Question,string Answer);
