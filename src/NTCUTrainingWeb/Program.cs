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
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=PipelineEndpoints.MaxUploadBytes+1024*1024);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o=>o.MultipartBodyLengthLimit=PipelineEndpoints.MaxUploadBytes+1024*1024);
builder.Services.AddSingleton<MediaStorage>();
builder.Services.AddSingleton<OnlinePresence>();
builder.Services.AddSingleton<MediaServiceStatus>();
builder.Services.AddHostedService(sp=>sp.GetRequiredService<MediaServiceStatus>());
builder.Services.AddDbContext<TrainingDb>(options =>
{
    PipelineDatabase.Configure(options,builder.Configuration);
});
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath,"App_Data","keys")));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath="/"; o.Cookie.Name="NTCU.LMS.Training.Session"; o.Cookie.HttpOnly=true; o.Cookie.SameSite=SameSiteMode.Lax; o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest; o.ExpireTimeSpan=TimeSpan.FromHours(8); o.Events.OnRedirectToLogin=ctx => { ctx.Response.StatusCode=401; return Task.CompletedTask; }; o.Events.OnValidatePrincipal=LearnerAccounts.ValidatePrincipal; })
    .AddCookie(AdminSecurity.Scheme,o => { o.LoginPath="/admin/login.html";o.Cookie.Name="NTCU.LMS.Admin.Session";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest;o.ExpireTimeSpan=TimeSpan.FromHours(4);o.SlidingExpiration=false;o.Events.OnRedirectToLogin=ctx=>{ctx.Response.StatusCode=401;return Task.CompletedTask;}; });
builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();
builder.Services.AddHostedService<CourseReminderService>();
builder.Services.AddHostedService<CertificateMailService>();
builder.Services.AddSingleton<AdminRoleStore>();
builder.Services.AddRateLimiter(options => {
    options.RejectionStatusCode=429;
    options.AddPolicy("admin-register",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(10),QueueLimit=0,AutoReplenishment=true}));
    options.AddPolicy("assistant-ask",ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions {
            PermitLimit=18,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true
        }));
    options.AddPolicy("admin-login",ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions {
            PermitLimit=5,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true
        }));
});
builder.Services.AddAntiforgery(o => { o.HeaderName="X-CSRF-TOKEN"; o.Cookie.Name="NTCU.LMS.CSRF"; o.Cookie.HttpOnly=true; });
builder.Services.AddHttpClient("Resend",client=>client.Timeout=TimeSpan.FromSeconds(15));
builder.Services.AddScoped<MailService>();
builder.Services.AddSingleton<TokenService>();
var app = builder.Build();
Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath,"App_Data"));
using (var scope=app.Services.CreateScope()) {
    var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
    if(app.Environment.IsDevelopment() && app.Configuration["Database:InitializeMode"]=="EnsureCreated") await db.Database.EnsureCreatedAsync();
    else await db.Database.MigrateAsync();
}
if(args.Contains("--create-admin")){await AdminSetup.CreateAsync(app.Services);return;}
if(args.Contains("--configure-dev-admin")){
    await AdminSetup.ConfigureDevelopmentAsync(app.Services,Environment.GetEnvironmentVariable("NTCU_SETUP_EMAIL")??"",Environment.GetEnvironmentVariable("NTCU_SETUP_LOGIN")??"",Environment.GetEnvironmentVariable("NTCU_SETUP_PASSWORD")??"");return;
}
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/error"); app.UseHsts(); app.UseHttpsRedirection(); }
// Acorn exposes only its empty login shell; every management API still enforces authentication.
app.Use(async (ctx,next) => {
    if(ctx.Request.Path.StartsWithSegments("/admin") || ctx.Request.Path.StartsWithSegments("/admin-acorn-ecommerce")) {
        ctx.Response.Headers.CacheControl="no-store";
    }
    if(ctx.Request.Path.Value is "/admin/login.html" or "/admin/login.js") {
        ctx.Response.Redirect("/admin-acorn-ecommerce/Dashboard.html");return;
    }
    if(ctx.Request.Path.Value is "/admin" or "/admin/" or "/admin/index.html") {
        var auth=await ctx.AuthenticateAsync(AdminSecurity.Scheme);
        if(!auth.Succeeded) {ctx.Response.Redirect("/admin-acorn-ecommerce/Dashboard.html");return;}
        var db=ctx.RequestServices.GetRequiredService<TrainingDb>();
        var id=AdminSecurity.MemberId(auth.Principal!);
        var member=id.HasValue?await AdminAccountEligibility.Members(db).AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id.Value):null;
        var roleStore=ctx.RequestServices.GetRequiredService<AdminRoleStore>();
        var rights=member is null || await AdminSecurity.IsSessionRevoked(db,auth.Principal!)?new HashSet<string>():await roleStore.GetPermissions(member.Id,member.Email,AdminSecurity.BootstrapEmail(ctx.RequestServices.GetRequiredService<IConfiguration>()));
        if(rights.Count==0){ctx.Response.Redirect("/admin-acorn-ecommerce/Dashboard.html");return;}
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
app.MapGet("/api/courses/{id:int}/cover", async (int id, TrainingDb db, HttpContext http) => {
    var now=DateTime.UtcNow;
    if(!await db.Courses.AnyAsync(c=>c.Id==id&&c.Published&&!c.Archived&&(c.PublishDate==null||c.PublishDate<=now)&&(c.UnpublishDate==null||c.UnpublishDate.Value.AddDays(1)>now)))return Results.NotFound();
    var cover=await db.CatalogFiles.AsNoTracking().FirstOrDefaultAsync(f=>f.CourseId==id&&f.Kind=="cover");
    if(cover==null)return Results.NotFound();
    http.Response.Headers.CacheControl="no-store";http.Response.Headers["X-Content-Type-Options"]="nosniff";
    return Results.File(cover.Content,cover.ContentType);
});
app.MapCourseTrials();
app.MapGet("/api/courses", async (TrainingDb db) => await db.Courses.Where(x=>x.Published&&!x.Archived&&(x.PublishDate==null||x.PublishDate<=DateTime.UtcNow)&&(x.UnpublishDate==null||x.UnpublishDate.Value.AddDays(1)>DateTime.UtcNow)).OrderByDescending(x=>x.PublishDate).ThenByDescending(x=>x.Id).Select(x=>new {x.Id,x.Name,x.Category,x.Description,x.Tag,x.PublishDate,hasCover=db.CatalogFiles.Any(f=>f.CourseId==x.Id&&f.Kind=="cover"),x.DurationSeconds,x.RequiredSeconds,x.PassingScore,hasVideo=x.VideoUrl!=null||db.CourseVideos.Any(v=>v.CourseId==x.Id)}).ToListAsync());
app.MapGet("/api/contact",()=>Results.Ok(new { unit="國立臺中教育大學（展示資料）", notice="正式承辦窗口與電話須由機關確認後填入。" }));

app.MapCourseReminders();
app.MapPost("/api/register", async (RegisterRequest req, TrainingDb db, MailService mail, TokenService tokens, IDataProtectionProvider provider, HttpContext http, IWebHostEnvironment env) =>
{
    string email=req.Email?.Trim().ToLowerInvariant()??"";
    if (string.IsNullOrWhiteSpace(req.Name)||string.IsNullOrWhiteSpace(req.CitizenId)||string.IsNullOrWhiteSpace(req.County)||string.IsNullOrWhiteSpace(req.Organization)||string.IsNullOrWhiteSpace(req.TeacherCategory)||!email.Contains('@')||req.Password?.Length<10)
        return Results.BadRequest(new {error="請完整填寫註冊資料；密碼至少 10 個字元。"});
    if (await db.Members.AnyAsync(x=>x.Email==email)) return Results.BadRequest(new {error="此電子郵件已註冊，請登入或使用忘記密碼。"});
    if (!mail.IsConfigured && !env.IsDevelopment()) return Results.Problem("正式環境尚未設定電子郵件服務。",statusCode:503);
    var protector=provider.CreateProtector("member-sensitive-id-v1");
    var user=new Member{Name=req.Name.Trim(), Email=email, CitizenIdEncrypted=protector.Protect(req.CitizenId.Trim()), County=req.County.Trim(), Organization=req.Organization.Trim(),TeacherCategory=req.TeacherCategory.Trim(),PasswordHash=Passwords.Hash(req.Password!),LearnerStatus=LearnerStatuses.Pending};
    db.Members.Add(user); await db.SaveChangesAsync();
    string verify=$"{http.Request.Scheme}://{http.Request.Host}/?verify={Uri.EscapeDataString(tokens.ForEmail(user.Id))}";
    await mail.SendAsync(email,"線上研習網站：電子郵件驗證",$"請於 24 小時內開啟連結完成驗證：{verify}");
    return Results.Ok(new {message="註冊完成，請至信箱完成驗證；管理者核可後即可登入。",devLink=env.IsDevelopment() && !mail.IsConfigured ? verify:null});
});
app.MapPost("/api/verify", async (TokenRequest req, TokenService tokens,TrainingDb db) =>
{
    if (!tokens.TryEmail(req.Token??"",out int id)) return Results.BadRequest(new {error="驗證連結失效，請重新申請。"});
    var user=await db.Members.FindAsync(id); if (user is null) return Results.BadRequest(new {error="帳號不存在。"});
    user.EmailVerified=true;await db.SaveChangesAsync();return Results.Ok(new {message=user.LearnerStatus==LearnerStatuses.Approved?"信箱驗證完成，請登入。":"信箱驗證完成，管理者核可後即可登入。"});
});
app.MapPost("/api/login", async (LoginRequest req,TrainingDb db,HttpContext http) =>
{
    string email=req.Email?.Trim().ToLowerInvariant()??"";
    var member=await db.Members.FirstOrDefaultAsync(x=>x.Email==email);
    if (member is null || !Passwords.Verify(req.Password??"",member.PasswordHash)) return Results.BadRequest(new {error="電子郵件或密碼錯誤。"});
    if (!member.EmailVerified) return Results.BadRequest(new {error="請先完成電子郵件驗證。"});
    if (LearnerAccounts.LoginDenial(member) is string denial) return Results.BadRequest(new {error=denial});
    var identity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,member.Id.ToString()),new Claim(ClaimTypes.Name,member.Name)},CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(identity),new AuthenticationProperties{IsPersistent=req.RememberMe,ExpiresUtc=req.RememberMe?DateTimeOffset.UtcNow.AddDays(7):DateTimeOffset.UtcNow.AddHours(8),AllowRefresh=false});
    return Results.Ok(new {id=member.Id,name=member.Name});
});
app.MapPost("/api/logout",async (HttpContext http,TrainingDb db)=>{var uid=GetMemberId(http);await db.PlaybackGrants.Where(x=>x.UserId==uid&&x.IsLearner).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));await http.SignOutAsync();return Results.Ok(new {message="已登出"});}).RequireAuthorization();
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
app.MapPost("/api/presence", (HttpContext http,OnlinePresence presence,MediaServiceStatus mediaStatus)=>{
 const string cookie="NTCU.Presence";var visitor=http.Request.Cookies[cookie];
 if(!Guid.TryParseExact(visitor,"N",out _)){visitor=Guid.NewGuid().ToString("N");http.Response.Cookies.Append(cookie,visitor,new CookieOptions{HttpOnly=true,Secure=http.Request.IsHttps,SameSite=SameSiteMode.Strict,Path=http.Request.PathBase.HasValue?http.Request.PathBase.Value!:"/"});}
 http.Response.Headers.CacheControl="no-store";
 return Results.Ok(new{online=presence.Touch(visitor!,AdminSecurity.MemberId(http.User),DateTime.UtcNow),watching=presence.Watching(DateTime.UtcNow),mediaStatus=mediaStatus.Status,windowSeconds=120});
});
app.MapGet("/api/my-courses", async (HttpContext http,TrainingDb db)=>
{
    var id=GetMemberId(http);
    var rows=new List<object>();
    var surveyOff=await db.CourseSurveySettings.Where(x=>!x.Enabled).Select(x=>x.CourseId).ToListAsync();
    foreach(var e in await db.Enrollments.Where(x=>x.MemberId==id).ToListAsync()){var c=await db.Courses.FindAsync(e.CourseId);if(c==null)continue;var r=await LearningRules.Rule(db,c,e);var complete=await LearningRules.Complete(db,c,e);rows.Add(new{c.Id,c.Name,c.Category,c.Description,c.DurationSeconds,requiredSeconds=r.WatchSeconds,passingScore=r.ScoreMin,hasVideo=c.VideoUrl!=null||await db.CourseVideos.AnyAsync(x=>x.CourseId==c.Id),watchedSeconds=LearningRules.EffectiveSeconds(e),bestScore=await LearningRules.Score(db,e,r),e.EnrolledUtc,e.AwardedHours,completed=complete,canCancel=await EnrollmentEligibility.CanCancelAsync(db,e),surveyEnabled=!surveyOff.Contains(c.Id)});}await db.SaveChangesAsync();return Results.Ok(rows);
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/enroll",async (int id,HttpContext http,TrainingDb db)=>
{
    var course=await db.Courses.FindAsync(id); if(course is null||!LearningRules.Available(course,DateTime.UtcNow))return Results.NotFound();
    int user=GetMemberId(http);
    if(!await db.Enrollments.AnyAsync(x=>x.CourseId==id&&x.MemberId==user)){
        if(course.RegistrationDeadline?.Date.AddDays(1)<=DateTime.UtcNow)return Results.BadRequest(new{error="已超過報名截止日。"});
        if((course.Types&1)!=0&&course.Capacity>0&&await db.Enrollments.CountAsync(x=>x.CourseId==id)>=course.Capacity)return Results.BadRequest(new{error="課程名額已滿。"});
        course.Revision++;db.Enrollments.Add(new Enrollment{CourseId=id,MemberId=user,RuleId=await db.CourseRules.Where(x=>x.CourseId==id).OrderByDescending(x=>x.Version).Select(x=>(int?)x.Id).FirstOrDefaultAsync()});
        try{await db.SaveChangesAsync();}catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="報名狀態已變更，請重新確認名額。"});}
    }
    return Results.Ok(new {message="已加入我的課程。"});
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/cancel",async (int id,HttpContext http,TrainingDb db)=>
{
    await using var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    int user=GetMemberId(http);
    var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.CourseId==id&&x.MemberId==user);
    if(e is null)return Results.NotFound(new{error="找不到此課程的選修紀錄。"});
    // 僅限尚未開始研習：無有效觀看、無章節觀看秒數、無測驗、未完課，以保留學習紀錄。
    if(!await EnrollmentEligibility.CanCancelAsync(db,e))return Results.BadRequest(new{error="此課程已開始研習，為保留學習紀錄無法取消選修。"});
    db.VideoWatches.RemoveRange(await db.VideoWatches.Where(x=>x.EnrollmentId==e.Id).ToListAsync());
    db.CourseReminderPreferences.RemoveRange(await db.CourseReminderPreferences.Where(x=>x.MemberId==user&&x.CourseId==id).ToListAsync());
    db.Enrollments.Remove(e);
    var course=await db.Courses.FindAsync(id);if(course!=null)course.Revision++;
    db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"learner.enrollment.cancel",id,$"enrollment:{e.Id}","enrolled","cancelled","學員自行取消選修（未開始研習）"));
    try{await db.SaveChangesAsync();await transaction.CommitAsync();}catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="選修狀態已變更，請重新整理後再試。"});}
    return Results.Ok(new{message="已取消選修。"});
}).RequireAuthorization();
app.MapGet("/api/courses/{id:int}/video", async (int id, HttpContext http,TrainingDb db)=>
{
    int user=GetMemberId(http);
    if(!await db.Enrollments.AnyAsync(e=>e.MemberId==user&&e.CourseId==id))return Results.Forbid();
    var c=await db.Courses.FindAsync(id);if(c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();if(await db.CourseChapters.AnyAsync(x=>x.CourseId==id))return Results.BadRequest(new{error="請使用課程章節播放器。"});return c.VideoUrl is null?Results.BadRequest(new {error="此課程尚未上傳正式影片教材。"}):Results.Ok(new {c.VideoUrl,c.DurationSeconds,c.RequiredSeconds});
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/watch/start",async (int id,HttpContext http,TrainingDb db)=>
{
    int user=GetMemberId(http);
    if (!await db.Enrollments.AnyAsync(x=>x.MemberId==user&&x.CourseId==id))return Results.Forbid();
    var c=await db.Courses.FindAsync(id);if(c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();if(c.VideoUrl is null)return Results.BadRequest(new {error="尚無教材。"});
    if(await db.CourseRules.AnyAsync(x=>x.CourseId==id))return Results.BadRequest(new{error="請從章節影片開始觀看。"});
    var s=new WatchSession{MemberId=user,CourseId=id};db.WatchSessions.Add(s);await db.SaveChangesAsync();return Results.Ok(new {session=s.Id});
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/watch/ping",async (int id,WatchPingRequest req,HttpContext http,TrainingDb db)=>
{
    int user=GetMemberId(http);
    var session=await db.WatchSessions.FirstOrDefaultAsync(x=>x.Id==req.Session&&x.MemberId==user&&x.CourseId==id);
    var c=await db.Courses.FindAsync(id);
    var enrollment=await db.Enrollments.FirstOrDefaultAsync(x=>x.CourseId==id&&x.MemberId==user);
    if(session is null||c is null||enrollment is null)return Results.Forbid();if(!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();
    if(await db.CourseRules.AnyAsync(x=>x.CourseId==id))return Results.BadRequest(new{error="請從章節影片開始觀看。"});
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
    if(!await db.Courses.AnyAsync(x=>x.Id==id&&x.Published&&!x.Archived&&(x.PublishDate==null||x.PublishDate<=DateTime.UtcNow)&&(x.UnpublishDate==null||x.UnpublishDate.Value.AddDays(1)>DateTime.UtcNow)))return Results.NotFound();
    if(await db.CourseRules.AnyAsync(x=>x.CourseId==id))return Results.BadRequest(new{error="請透過新版測驗開始端點取得試卷。"});
    var enrollment=await db.Enrollments.SingleAsync(x=>x.MemberId==user&&x.CourseId==id);var course=await db.Courses.FindAsync(id);if(course==null||!await LearningEndpoints.WatchedAllVideos(db,course,enrollment))return Results.BadRequest(new{error="請先完整觀看本課程所有影片，再參加測驗。"});
    var items=await db.ExamQuestions.Where(x=>x.CourseId==id).OrderBy(x=>x.Order).ToListAsync();
    return Results.Ok(items.Select(x=>new {x.Id,x.Prompt,options=JsonSerializer.Deserialize<string[]>(x.OptionsJson)}));
}).RequireAuthorization();
app.MapPost("/api/courses/{id:int}/exam",async (int id,ExamRequest req,HttpContext http,TrainingDb db)=>
{
    var user=GetMemberId(http);
    var enrollment=await db.Enrollments.FirstOrDefaultAsync(x=>x.MemberId==user&&x.CourseId==id);
    if(enrollment is null)return Results.Forbid();
    var course=await db.Courses.FindAsync(id);if(course==null||!LearningRules.Available(course,DateTime.UtcNow)||!await LearningEndpoints.WatchedAllVideos(db,course,enrollment))return Results.BadRequest(new{error="請先完整觀看本課程所有影片，再參加測驗。"});
    if(await db.CourseRules.AnyAsync(x=>x.CourseId==id))return Results.BadRequest(new{error="請透過新版試卷交卷端點提交。"});
    var questions=await db.ExamQuestions.Where(x=>x.CourseId==id&&x.Enabled&&!x.Deleted).ToListAsync();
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
    CourseSurveys.Answers? answers=null;CourseSurveys.DynamicAnswers? form=null;
    if(req.Form is not null){var (invalid,result)=await CourseSurveys.ValidateFormAsync(db,id,req.Form,req.Comment);if(invalid is not null)return Results.BadRequest(new{error=invalid});form=result;}
    else if(req.Answers is not null){var invalid=CourseSurveys.Validate(req.Answers,req.Rating,out answers);if(invalid is not null)return Results.BadRequest(new{error=invalid});}
    if(!await CourseSurveys.IsEnabled(db,id))return Results.BadRequest(new{error="此課程目前未開放滿意度問卷。"});
    int user=GetMemberId(http);
    if(!await db.Enrollments.AnyAsync(x=>x.MemberId==user&&x.CourseId==id&&(x.WatchedSeconds+x.AdjustedSeconds>0||db.ExamAttempts.Any(a=>a.CourseId==id&&a.MemberId==user))))return Results.BadRequest(new {error="僅限已開始研習的課程填寫問卷。"});
    var s=await db.SurveyResponses.FirstOrDefaultAsync(x=>x.MemberId==user&&x.CourseId==id);
    if(s is null)db.SurveyResponses.Add(s=new SurveyResponse{MemberId=user,CourseId=id});
    s.Rating=req.Rating;s.SubmittedUtc=DateTime.UtcNow;
    if(form is not null){s.Comment=form.Comment;s.AnswersJson=CourseSurveys.SerializeDynamic(form);s.FormVersion=CourseSurveys.DynamicFormVersion;}
    else if(answers is not null){s.Comment=answers.Comment;s.AnswersJson=CourseSurveys.Serialize(answers);s.FormVersion=CourseSurveys.FormVersion;}
    else{s.Comment=req.Comment??"";s.AnswersJson="";s.FormVersion=0;}
    await db.SaveChangesAsync();return Results.Ok(new{message="問卷已儲存，謝謝填答。"});
}).RequireAuthorization();
app.MapGet("/api/courses/{id:int}/certificate",async (int id,HttpContext http,TrainingDb db)=>
{
    int memberId = GetMemberId(http);
    var e=await db.Enrollments.FirstOrDefaultAsync(x=>x.MemberId==memberId&&x.CourseId==id);
    var c=await db.Courses.FindAsync(id);var m=await db.Members.FindAsync(memberId);
    if(e is null||c is null||m is null||!await LearningRules.Complete(db,c,e))return Results.BadRequest(new {error="尚未達成研習完成條件。"});
    await db.SaveChangesAsync();
    string safeName=System.Net.WebUtility.HtmlEncode(m.Name),safeCourse=System.Net.WebUtility.HtmlEncode(c.Name);
    string html=$"<!doctype html><html lang='zh-Hant'><meta charset='utf-8'><title>研習證明（展示）</title><style>body{{font-family:'Microsoft JhengHei',sans-serif;padding:3rem;text-align:center}}article{{max-width:760px;margin:auto;border:5px double #43546b;padding:4rem}}h1{{font-size:34px}}p{{font-size:22px;line-height:2}}small{{color:#b00020}}@media print{{button{{display:none}}}}</style><article><h1>線上研習完成證明</h1><p>學員：{safeName}</p><p>研習課程：{safeCourse}</p><p>有效觀看秒數：{LearningRules.EffectiveSeconds(e)} 秒<br>採計成績：{await LearningRules.Score(db,e,await LearningRules.Rule(db,c,e))} 分<br>核定時數：{e.AwardedHours} 小時</p><p>產生日期：{DateTime.UtcNow:yyyy-MM-dd}</p><small>系統展示版，非正式核發之研習證明</small><p><button onclick='print()'>列印／另存 PDF</button></p></article></html>";
    return Results.Content(html,"text/html; charset=utf-8");
}).RequireAuthorization();

// Independent management login. Admin and student session cookies are isolated.
app.MapGet("/api/admin/auth/session",AdminSecurity.Session);
app.MapPost("/api/admin/auth/login",AdminSecurity.Login).RequireRateLimiting("admin-login");
app.MapPost("/api/admin/auth/forgot",async(AdminRecoveryInput input,MailService mail,TokenService tokens,TrainingDb db,HttpContext http)=>{
    var email=(input.Email??"").Trim().ToLowerInvariant();
    if(email.Length>254 || !System.Net.Mail.MailAddress.TryCreate(email,out _))return Results.BadRequest(new{error="請輸入有效的 Email。"});
    if(!mail.IsConfigured || mail.PublicBaseUrl is null)return Results.Json(new{error="郵件服務尚未設定，請聯絡系統管理員協助重設密碼。"},statusCode:503);
    var member=await AdminAccountEligibility.Members(db).AsNoTracking().FirstOrDefaultAsync(m=>m.Email==email);
    if(member is not null){
        var link=$"{mail.PublicBaseUrl}/?reset={Uri.EscapeDataString(tokens.ForReset(member.Id))}";
        try{await mail.SendAsync(member.Email,"管理後台：重設密碼",$"此連結 30 分鐘內有效：{link}");}
        catch(MailDeliveryException){return Results.Json(new{error="目前無法寄送通知，請稍後再試或聯絡系統管理員。"},statusCode:503);}
    }
    return Results.Ok(new{message="若此信箱符合重設資格，將收到密碼重設通知。"});
}).RequireRateLimiting("admin-login");
app.MapPost("/api/admin/auth/logout",async (HttpContext http,TrainingDb db)=>{
    var auth=await http.AuthenticateAsync(AdminSecurity.Scheme);
    if(auth.Principal is not null){
        http.User=auth.Principal;var user=AdminSecurity.MemberId(http.User);var session=http.User.FindFirst("session_id")?.Value??"legacy";
        await db.PlaybackGrants.Where(g=>g.UserId==user && g.SessionId==session).ExecuteUpdateAsync(s=>s.SetProperty(g=>g.Revoked,true));
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,"auth.logout",null,session,"authenticated","signed out","管理員登出"));await db.SaveChangesAsync();
    }
    await http.SignOutAsync(AdminSecurity.Scheme);return Results.Ok(new {message="後台已登出"});
});
app.MapAdminRegistration();
app.MapArchitectureHelp();
app.MapPipeline(); app.MapLearning();
app.MapAdminEndpoints();
CourseSurveys.MapLearner(app);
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
record LoginRequest(string? Email,string? Password,bool RememberMe=false);
record TokenRequest(string? Token);
record EmailRequest(string Email);
record ResetRequest(string? Token,string? Password);
record ProfileRequest(string County,string Organization,string TeacherCategory);
record WatchPingRequest(Guid Session,double Position,bool Playing);
record ExamRequest(Dictionary<int,int> Answers);
record SurveyRequest(int Rating,string? Comment,SurveyAnswersInput? Answers=null,SurveyFormInput? Form=null);
record AdminRecoveryInput(string? Email);

