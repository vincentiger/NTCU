using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NTCUTrainingWeb;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<TrainingDb>(options =>
{
    string cs = builder.Configuration["Database:ConnectionString"] ?? "Data Source=App_Data/training.db";
    if (builder.Configuration["Database:Provider"]?.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) == true) options.UseSqlServer(cs);
    else options.UseSqlite(cs);
});
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath,"App_Data","keys")));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath="/"; o.Cookie.Name="NTCU.Training.Session"; o.Cookie.HttpOnly=true; o.Cookie.SameSite=SameSiteMode.Lax; o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest; o.ExpireTimeSpan=TimeSpan.FromHours(8); o.Events.OnRedirectToLogin=ctx => { ctx.Response.StatusCode=401; return Task.CompletedTask; }; })
    .AddCookie(AdminSecurity.Scheme,o => { o.LoginPath="/admin/login.html";o.Cookie.Name="NTCU.Admin.Session";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest;o.ExpireTimeSpan=TimeSpan.FromHours(4);o.SlidingExpiration=false;o.Events.OnRedirectToLogin=ctx=>{ctx.Response.StatusCode=401;return Task.CompletedTask;}; });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<AdminRoleStore>();
builder.Services.AddRateLimiter(options => {
    options.RejectionStatusCode=429;
    options.AddPolicy("assistant-ask",ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions {
            PermitLimit=18,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true
        }));
    options.AddPolicy("admin-login",ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions {
            PermitLimit=5,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true
        }));
});
builder.Services.AddAntiforgery(o => { o.HeaderName="X-CSRF-TOKEN"; o.Cookie.Name="NTCU.CSRF"; o.Cookie.HttpOnly=true; });
builder.Services.AddScoped<MailService>();
builder.Services.AddSingleton<TokenService>();
var app = builder.Build();
Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath,"App_Data"));
using (var scope=app.Services.CreateScope()) { var db=scope.ServiceProvider.GetRequiredService<TrainingDb>(); await db.Database.EnsureCreatedAsync(); await Seed.RunAsync(db); }
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/error"); app.UseHsts(); app.UseHttpsRedirection(); }
// Restrict the management shell on the server: unauthenticated visitors never receive its HTML.
app.Use(async (ctx,next) => {
    if(ctx.Request.Path.StartsWithSegments("/admin")) {
        ctx.Response.Headers.CacheControl="no-store";
    }
    if(ctx.Request.Path.Value is "/admin" or "/admin/" or "/admin/index.html") {
        var auth=await ctx.AuthenticateAsync(AdminSecurity.Scheme);
        if(!auth.Succeeded) {ctx.Response.Redirect("/admin/login.html");return;}
        var db=ctx.RequestServices.GetRequiredService<TrainingDb>();
        var id=AdminSecurity.MemberId(auth.Principal!);
        var member=id.HasValue?await db.Members.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id.Value && x.EmailVerified):null;
        var roleStore=ctx.RequestServices.GetRequiredService<AdminRoleStore>();
        var rights=member is null?new HashSet<string>():await roleStore.GetPermissions(member.Id,member.Email,AdminSecurity.BootstrapEmail(ctx.RequestServices.GetRequiredService<IConfiguration>()));
        if(rights.Count==0){ctx.Response.Redirect("/admin/login.html");return;}
    }
    await next();
});
app.UseDefaultFiles(); app.UseStaticFiles(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
app.Use(async (ctx,next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api") && HttpMethods.IsPost(ctx.Request.Method))
    {
        var anti=ctx.RequestServices.GetRequiredService<IAntiforgery>();
        if (!await anti.IsRequestValidAsync(ctx)) { ctx.Response.StatusCode=400; await ctx.Response.WriteAsJsonAsync(new { error="安全驗證已過期，請重新整理頁面。"}); return; }
    }
    await next();
});

app.MapGet("/api/session", (HttpContext http, IAntiforgery anti) =>
{
    var t=anti.GetAndStoreTokens(http);
    return Results.Ok(new { csrf=t.RequestToken, user=http.User.Identity?.IsAuthenticated==true ? new { id=GetMemberId(http), name=http.User.Identity.Name } : null });
});
app.MapGet("/api/announcements", async (TrainingDb db) => await db.Announcements.OrderByDescending(x=>x.PublishedUtc).Select(x=>new {x.Id,x.Title,x.Body,x.PublishedUtc}).ToListAsync());
app.MapGet("/api/faq", async (TrainingDb db) => await db.Faqs.OrderBy(x=>x.Id).Select(x=>new {x.Question,x.Answer}).ToListAsync());
// 公開展示排程：由 App_Data/course-schedules.json 提供，與課程資料表 ID 關聯。
// 不變更既有 DB Schema；正式環境應改用資料庫課程排程管理與核准發布機制。
app.MapGet("/api/course-schedules", (IWebHostEnvironment env) =>
{
    var path = Path.Combine(env.ContentRootPath, "App_Data", "course-schedules.json");
    if (!File.Exists(path)) return Results.Json(Array.Empty<object>());
    try
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return Results.Json(Array.Empty<object>());
        return Results.Json(doc.RootElement.Clone());
    }
    catch (JsonException) { return Results.Problem("課程行事曆資料格式錯誤。", statusCode: 500); }
});
app.MapGet("/api/courses", async (TrainingDb db) => await db.Courses.Where(x=>x.Published).OrderBy(x=>x.Id).Select(x=>new {x.Id,x.Name,x.Category,x.Description,x.DurationSeconds,x.RequiredSeconds,x.PassingScore,hasVideo=x.VideoUrl!=null}).ToListAsync());
app.MapGet("/api/contact",()=>Results.Ok(new { unit="國立臺中教育大學（展示資料）", notice="正式承辦窗口與電話須由機關確認後填入。" }));

app.MapPost("/api/register", async (RegisterRequest req, TrainingDb db, MailService mail, TokenService tokens, IDataProtectionProvider provider, HttpContext http, IWebHostEnvironment env) =>
{
    string email=req.Email?.Trim().ToLowerInvariant()??"";
    if (string.IsNullOrWhiteSpace(req.Name)||string.IsNullOrWhiteSpace(req.CitizenId)||string.IsNullOrWhiteSpace(req.County)||string.IsNullOrWhiteSpace(req.Organization)||string.IsNullOrWhiteSpace(req.TeacherCategory)||!email.Contains('@')||req.Password?.Length<10)
        return Results.BadRequest(new {error="請完整填寫註冊資料；密碼至少 10 個字元。"});
    if (await db.Members.AnyAsync(x=>x.Email==email)) return Results.BadRequest(new {error="此電子郵件已註冊，請登入或使用忘記密碼。"});
    if (!mail.IsConfigured && !env.IsDevelopment()) return Results.Problem("正式環境尚未設定電子郵件服務。",statusCode:503);
    var protector=provider.CreateProtector("member-sensitive-id-v1");
    var user=new Member{Name=req.Name.Trim(), Email=email, CitizenIdEncrypted=protector.Protect(req.CitizenId.Trim()), County=req.County.Trim(), Organization=req.Organization.Trim(),TeacherCategory=req.TeacherCategory.Trim(),PasswordHash=Passwords.Hash(req.Password!)};
    db.Members.Add(user); await db.SaveChangesAsync();
    string verify=$"{http.Request.Scheme}://{http.Request.Host}/?verify={Uri.EscapeDataString(tokens.ForEmail(user.Id))}";
    await mail.SendAsync(email,"線上研習網站：電子郵件驗證",$"請於 24 小時內開啟連結完成驗證：{verify}");
    return Results.Ok(new {message="註冊完成，請至信箱驗證。",devLink=env.IsDevelopment() && !mail.IsConfigured ? verify:null});
});
app.MapPost("/api/verify", async (TokenRequest req, TokenService tokens,TrainingDb db) =>
{
    if (!tokens.TryEmail(req.Token??"",out int id)) return Results.BadRequest(new {error="驗證連結失效，請重新申請。"});
    var user=await db.Members.FindAsync(id); if (user is null) return Results.BadRequest(new {error="帳號不存在。"});
    user.EmailVerified=true;await db.SaveChangesAsync();return Results.Ok(new {message="信箱驗證完成，請登入。"});
});
app.MapPost("/api/login", async (LoginRequest req,TrainingDb db,HttpContext http) =>
{
    string email=req.Email?.Trim().ToLowerInvariant()??"";
    var member=await db.Members.FirstOrDefaultAsync(x=>x.Email==email);
    if (member is null || !Passwords.Verify(req.Password??"",member.PasswordHash)) return Results.BadRequest(new {error="電子郵件或密碼錯誤。"});
    if (!member.EmailVerified) return Results.BadRequest(new {error="請先完成電子郵件驗證。"});
    var identity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,member.Id.ToString()),new Claim(ClaimTypes.Name,member.Name)},CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(identity));
    return Results.Ok(new {id=member.Id,name=member.Name});
});
app.MapPost("/api/logout",async (HttpContext http)=>{await http.SignOutAsync();return Results.Ok(new {message="已登出"});}).RequireAuthorization();
app.MapPost("/api/password/forgot",async (EmailRequest req,TrainingDb db, MailService mail,TokenService tokens,HttpContext http,IWebHostEnvironment env)=>
{
    if (!mail.IsConfigured && !env.IsDevelopment()) return Results.Problem("正式環境尚未設定電子郵件服務。",statusCode:503);
    var m=await db.Members.FirstOrDefaultAsync(x=>x.Email==req.Email.Trim().ToLower());
    string? link=null;
    if(m!=null) {link=$"{http.Request.Scheme}://{http.Request.Host}/?reset={Uri.EscapeDataString(tokens.ForReset(m.Id))}";await mail.SendAsync(m.Email,"線上研習網站：重設密碼",$"此連結 30 分鐘內有效：{link}");}
    return Results.Ok(new {message="若信箱已註冊，將收到密碼重設通知。",devLink=env.IsDevelopment()&&!mail.IsConfigured?link:null});
});
app.MapPost("/api/password/reset",async (ResetRequest req, TokenService tokens,TrainingDb db)=>
{
    if (req.Password?.Length<10) return Results.BadRequest(new {error="新密碼至少 10 個字元。"});
    if (!tokens.TryReset(req.Token??"",out var id)) return Results.BadRequest(new {error="重設連結失效。"});
    var m=await db.Members.FindAsync(id);if(m is null)return Results.BadRequest(new {error="找不到帳號。"});
    m.PasswordHash=Passwords.Hash(req.Password!);await db.SaveChangesAsync();return Results.Ok(new {message="密碼已更新，請登入。"});
});
app.MapGet("/api/me",async (HttpContext http,TrainingDb db)=>
{
    var m=await db.Members.FindAsync(GetMemberId(http));return m is null?Results.NotFound():Results.Ok(new {m.Id,m.Name,m.Email,m.County,m.Organization,m.TeacherCategory,m.RegisteredUtc});
}).RequireAuthorization();
app.MapPost("/api/me",async (ProfileRequest req, HttpContext http,TrainingDb db)=>
{
    var m=await db.Members.FindAsync(GetMemberId(http));if(m is null)return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.Organization)||string.IsNullOrWhiteSpace(req.County)||string.IsNullOrWhiteSpace(req.TeacherCategory))return Results.BadRequest(new {error="個人資料欄位不可空白。"});
    void Update(string field,string before,string after,Action action) {if(before==after)return;db.MemberAudits.Add(new MemberAudit{MemberId=m.Id,Field=field,Before=before,After=after});action();}
    Update("服務單位",m.Organization,req.Organization.Trim(),()=>m.Organization=req.Organization.Trim());
    Update("縣市",m.County,req.County.Trim(),()=>m.County=req.County.Trim());
    Update("教師類別",m.TeacherCategory,req.TeacherCategory.Trim(),()=>m.TeacherCategory=req.TeacherCategory.Trim());
    await db.SaveChangesAsync();return Results.Ok(new {message="個人資料更新完成。"});
}).RequireAuthorization();
app.MapGet("/api/me/audit", async (HttpContext http, TrainingDb db) =>
{
    int memberId = GetMemberId(http);
    return await db.MemberAudits.Where(x => x.MemberId == memberId)
        .OrderByDescending(x => x.ChangedUtc)
        .Select(x => new { x.Field, x.Before, x.After, x.ChangedUtc }).ToListAsync();
}).RequireAuthorization();
app.MapGet("/api/my-courses", async (HttpContext http,TrainingDb db)=>
{
    var id=GetMemberId(http);
    var rows=await (from e in db.Enrollments join c in db.Courses on e.CourseId equals c.Id where e.MemberId==id select new {c.Id,c.Name,c.Category,c.Description,c.DurationSeconds,c.RequiredSeconds,c.PassingScore,hasVideo=c.VideoUrl!=null,e.WatchedSeconds,e.BestScore,e.EnrolledUtc}).ToListAsync();
    return rows.Select(x=>new {x.Id,x.Name,x.Category,x.Description,x.DurationSeconds,x.RequiredSeconds,x.PassingScore,x.hasVideo,x.WatchedSeconds,x.BestScore,x.EnrolledUtc,completed=x.WatchedSeconds>=x.RequiredSeconds&&x.BestScore>=x.PassingScore});
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/enroll",async (int id,HttpContext http,TrainingDb db)=>
{
    var course=await db.Courses.FindAsync(id); if(course is null||!course.Published)return Results.NotFound();
    int user=GetMemberId(http);
    if(!await db.Enrollments.AnyAsync(x=>x.CourseId==id&&x.MemberId==user)){db.Enrollments.Add(new Enrollment{CourseId=id,MemberId=user});await db.SaveChangesAsync();}
    return Results.Ok(new {message="已加入我的課程。"});
}).RequireAuthorization();
app.MapGet("/api/courses/{id:int}/video", async (int id, HttpContext http,TrainingDb db)=>
{
    int user=GetMemberId(http);
    if(!await db.Enrollments.AnyAsync(e=>e.MemberId==user&&e.CourseId==id))return Results.Forbid();
    var c=await db.Courses.FindAsync(id);return c?.VideoUrl is null?Results.BadRequest(new {error="此課程尚未上傳正式影片教材。"}):Results.Ok(new {c.VideoUrl,c.DurationSeconds,c.RequiredSeconds});
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/watch/start",async (int id,HttpContext http,TrainingDb db)=>
{
    int user=GetMemberId(http);
    if (!await db.Enrollments.AnyAsync(x=>x.MemberId==user&&x.CourseId==id))return Results.Forbid();
    var c=await db.Courses.FindAsync(id);if(c?.VideoUrl is null)return Results.BadRequest(new {error="尚無教材。"});
    var s=new WatchSession{MemberId=user,CourseId=id};db.WatchSessions.Add(s);await db.SaveChangesAsync();return Results.Ok(new {session=s.Id});
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/watch/ping",async (int id,WatchPingRequest req,HttpContext http,TrainingDb db)=>
{
    int user=GetMemberId(http);
    var session=await db.WatchSessions.FirstOrDefaultAsync(x=>x.Id==req.Session&&x.MemberId==user&&x.CourseId==id);
    var c=await db.Courses.FindAsync(id);
    var enrollment=await db.Enrollments.FirstOrDefaultAsync(x=>x.CourseId==id&&x.MemberId==user);
    if(session is null||c is null||enrollment is null)return Results.Forbid();
    if(double.IsNaN(req.Position)||double.IsInfinity(req.Position)||req.Position<0||req.Position>c.DurationSeconds+2)return Results.BadRequest(new {error="播放位置無效。"});
    var now=DateTime.UtcNow;double elapsed=Math.Max(0,(now-session.LastPingUtc).TotalSeconds);
    int added=0;
    if(session.HasBaseline && req.Playing && elapsed>=0.3 && elapsed<=30 && req.Position>session.LastPosition && (req.Position-session.LastPosition)<=elapsed*1.35+1.5)
    {
        var intervals=JsonSerializer.Deserialize<List<int[]>>(enrollment.WatchedRangesJson)??new();
        int start=Math.Max(0,(int)Math.Floor(session.LastPosition));
        int end=Math.Min(c.DurationSeconds,(int)Math.Floor(req.Position));
        if(end>start)
        {
            intervals.Add(new[]{start,end}); intervals=Merge(intervals);
            added=intervals.Sum(v=>v[1]-v[0])-enrollment.WatchedSeconds;
            enrollment.WatchedSeconds=intervals.Sum(v=>v[1]-v[0]);
            enrollment.WatchedRangesJson=JsonSerializer.Serialize(intervals);
        }
    }
    session.HasBaseline=true;session.LastPosition=req.Position;session.LastPingUtc=now;
    await db.SaveChangesAsync();
    return Results.Ok(new {enrollment.WatchedSeconds,c.RequiredSeconds,credited=Math.Max(0,added),notice="快轉與重複區間不重複累計"});
}).RequireAuthorization();
app.MapGet("/api/courses/{id:int}/questions",async (int id,HttpContext http,TrainingDb db)=>
{
    var user=GetMemberId(http);if(!await db.Enrollments.AnyAsync(x=>x.MemberId==user&&x.CourseId==id&&x.WatchedSeconds>0))return Results.BadRequest(new {error="僅限已開始研習的課程填寫問卷。"});
    var items=await db.ExamQuestions.Where(x=>x.CourseId==id).OrderBy(x=>x.Order).ToListAsync();
    return Results.Ok(items.Select(x=>new {x.Id,x.Prompt,options=JsonSerializer.Deserialize<string[]>(x.OptionsJson)}));
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/exam",async (int id,ExamRequest req,HttpContext http,TrainingDb db)=>
{
    var user=GetMemberId(http);
    var enrollment=await db.Enrollments.FirstOrDefaultAsync(x=>x.MemberId==user&&x.CourseId==id);
    if(enrollment is null)return Results.Forbid();
    var questions=await db.ExamQuestions.Where(x=>x.CourseId==id).ToListAsync();
    if(questions.Count==0)return Results.BadRequest(new {error="此課程尚未建立題庫。"});
    if(questions.Any(q=>!req.Answers.ContainsKey(q.Id)))return Results.BadRequest(new {error="請先回答所有題目。"});
    int passed=questions.Count(q=>req.Answers[q.Id]==q.CorrectIndex);
    int score=100*passed/questions.Count;
    db.ExamAttempts.Add(new ExamAttempt{MemberId=user,CourseId=id,Score=score,AnswersJson=JsonSerializer.Serialize(req.Answers)});
    enrollment.BestScore=Math.Max(enrollment.BestScore,score);
    await db.SaveChangesAsync();
    var c=await db.Courses.FindAsync(id);
    return Results.Ok(new {score,bestScore=enrollment.BestScore,passed=score>=c!.PassingScore,completed=enrollment.WatchedSeconds>=c.RequiredSeconds&&enrollment.BestScore>=c.PassingScore});
}).RequireAuthorization();
app.MapGet("/api/exam/history/{id:int}", async (int id, HttpContext http, TrainingDb db) =>
{
    int memberId = GetMemberId(http);
    return await db.ExamAttempts.Where(x => x.MemberId == memberId && x.CourseId == id)
        .OrderByDescending(x => x.SubmittedUtc)
        .Select(x => new { x.Score, x.SubmittedUtc }).ToListAsync();
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/survey", async(int id,SurveyRequest req,HttpContext http,TrainingDb db)=>
{
    if(req.Rating<1||req.Rating>5||req.Comment?.Length>1000)return Results.BadRequest(new {error="請給 1～5 分並確認留言長度。"});
    int user=GetMemberId(http);
    if(!await db.Enrollments.AnyAsync(x=>x.MemberId==user&&x.CourseId==id&&x.WatchedSeconds>0))return Results.BadRequest(new {error="僅限已開始研習的課程填寫問卷。"});
    var s=await db.SurveyResponses.FirstOrDefaultAsync(x=>x.MemberId==user&&x.CourseId==id);
    if(s is null)db.SurveyResponses.Add(new SurveyResponse{MemberId=user,CourseId=id,Rating=req.Rating,Comment=req.Comment??""});
    else {s.Rating=req.Rating;s.Comment=req.Comment??"";s.SubmittedUtc=DateTime.UtcNow;}
    await db.SaveChangesAsync();return Results.Ok(new{message="問卷已儲存，謝謝填答。"});
}).RequireAuthorization();
app.MapGet("/api/courses/{id:int}/certificate",async (int id,HttpContext http,TrainingDb db)=>
{
    int memberId = GetMemberId(http);
    var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.MemberId==memberId&&x.CourseId==id);
    var c=await db.Courses.FindAsync(id);var m=await db.Members.FindAsync(memberId);
    if(e is null||c is null||m is null||e.WatchedSeconds<c.RequiredSeconds||e.BestScore<c.PassingScore)return Results.BadRequest(new {error="尚未達成研習完成條件。"});
    string safeName=System.Net.WebUtility.HtmlEncode(m.Name),safeCourse=System.Net.WebUtility.HtmlEncode(c.Name);
    string html=$"<!doctype html><html lang='zh-Hant'><meta charset='utf-8'><title>研習證明（展示）</title><style>body{{font-family:'Microsoft JhengHei',sans-serif;padding:3rem;text-align:center}}article{{max-width:760px;margin:auto;border:5px double #43546b;padding:4rem}}h1{{font-size:34px}}p{{font-size:22px;line-height:2}}small{{color:#b00020}}@media print{{button{{display:none}}}}</style><article><h1>線上研習完成證明</h1><p>學員：{safeName}</p><p>研習課程：{safeCourse}</p><p>有效觀看秒數：{e.WatchedSeconds} 秒<br>測驗最高成績：{e.BestScore} 分</p><p>產生日期：{DateTime.UtcNow:yyyy-MM-dd}</p><small>系統展示版，非正式核發之研習證明</small><p><button onclick='print()'>列印／另存 PDF</button></p></article></html>";
    return Results.Content(html,"text/html; charset=utf-8");
}).RequireAuthorization();

// Independent management login. Admin and student session cookies are isolated.
app.MapGet("/api/admin/auth/session",AdminSecurity.Session);
app.MapPost("/api/admin/auth/login",AdminSecurity.Login).RequireRateLimiting("admin-login");
app.MapPost("/api/admin/auth/logout",async (HttpContext http)=>{await http.SignOutAsync(AdminSecurity.Scheme);return Results.Ok(new {message="後台已登出"});});
app.MapAdminEndpoints();
DownloadLibrary.MapPublic(app);
WebsiteAssistant.Map(app);
app.MapGet("/health",()=>Results.Ok(new {status="ok"}));
app.MapPublicInformation();
app.MapGet("/error",()=>Results.Problem("系統發生錯誤，請稍後重試。"));
app.Run();

static int GetMemberId(HttpContext http)=>int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out int id)?id:0;
static List<int[]> Merge(List<int[]> ranges)
{
    ranges.Sort((a,b)=>a[0].CompareTo(b[0]));var merged=new List<int[]>();
    foreach(var r in ranges) {if(merged.Count>0&&merged[^1][1]>=r[0]) merged[^1][1]=Math.Max(merged[^1][1],r[1]);else merged.Add([r[0],r[1]]);}
    return merged;
}
record RegisterRequest(string? Name,string? CitizenId,string? County,string? Organization,string? TeacherCategory,string? Email,string? Password);
record LoginRequest(string? Email,string? Password);
record TokenRequest(string? Token);
record EmailRequest(string Email);
record ResetRequest(string? Token,string? Password);
record ProfileRequest(string County,string Organization,string TeacherCategory);
record WatchPingRequest(Guid Session,double Position,bool Playing);
record ExamRequest(Dictionary<int,int> Answers);
record SurveyRequest(int Rating,string? Comment);
