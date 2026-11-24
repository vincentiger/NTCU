using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public static class AdminSecurity
{
    public const string Scheme = "NTCU.Admin";
    public static readonly Dictionary<string,string> Permissions = new()
    {
        ["overview.read"]="管理總覽：檢視",["courses.read"]="課程：檢視",["courses.write"]="課程：新增與編輯",
        ["schedules.read"]="行事曆：檢視",["schedules.write"]="行事曆：維護",["members.read"]="學員：檢視",
        ["questions.read"]="題庫：檢視",["questions.write"]="題庫：新增與編輯",["learning.read"]="學習歷程：檢視",
        ["certificates.read"]="研習證明：檢視",["content.read"]="公告問答：檢視",["content.write"]="公告問答：維護",
        ["reports.read"]="統計報表：檢視與匯出",["settings.read"]="稽核紀錄：檢視",["roles.manage"]="角色與權限：管理"
    };
    public static readonly Dictionary<string,string[]> Defaults = new()
    {
        ["system_admin"] = Permissions.Keys.ToArray(),
        ["course_admin"] = ["overview.read","courses.read","courses.write","schedules.read","schedules.write","questions.read","questions.write","learning.read","content.read","content.write"],
        ["instructor"] = ["courses.read","schedules.read","questions.read","learning.read"],
        ["reviewer"] = ["overview.read","courses.read","schedules.read","members.read","learning.read","certificates.read","reports.read","settings.read"],
        ["support"] = ["courses.read","schedules.read","members.read","content.read","content.write"]
    };
    public static readonly Dictionary<string,string> RoleNames = new()
    {
        ["system_admin"]="系統管理員",["course_admin"]="課程管理員",["instructor"]="講師",
        ["reviewer"]="稽核／查核人員",["support"]="行政承辦"
    };
    public static string BootstrapEmail(IConfiguration config) =>
        (config["Administration:AdminEmail"] ?? Environment.GetEnvironmentVariable("NTCU_ADMIN_EMAIL") ?? "").Trim().ToLowerInvariant();
    public static int? MemberId(ClaimsPrincipal p) => int.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out int id)?id:null;

    public static async Task<IResult> Login(AdminLoginInput input, HttpContext http, TrainingDb db, AdminRoleStore roles, IConfiguration config)
    {
        string email=(input.Email ?? "").Trim().ToLowerInvariant();
        var member=await db.Members.AsNoTracking().FirstOrDefaultAsync(m=>m.Email==email);
        if(member is null || !member.EmailVerified || !Passwords.Verify(input.Password??"",member.PasswordHash))
            return Results.Json(new {error="帳號、密碼或驗證狀態不正確。"},statusCode:401);
        var perms=await roles.GetPermissions(member.Id,email,BootstrapEmail(config));
        if(perms.Count==0) return Results.Json(new {error="此帳號尚未被授權使用管理後台。"},statusCode:403);
        var identity=new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier,member.Id.ToString()),new Claim(ClaimTypes.Name,member.Name),
            new Claim(ClaimTypes.Email,member.Email)],Scheme);
        await http.SignInAsync(Scheme,new ClaimsPrincipal(identity),new AuthenticationProperties{IsPersistent=false,ExpiresUtc=DateTimeOffset.UtcNow.AddHours(4)});
        return Results.Ok(new {message="後台登入成功"});
    }
    public static async Task<IResult> Session(HttpContext http, IAntiforgery antiforgery, TrainingDb db, AdminRoleStore roles,IConfiguration config)
    {
        var token=antiforgery.GetAndStoreTokens(http);
        var auth=await http.AuthenticateAsync(Scheme);
        if(!auth.Succeeded || auth.Principal is null) return Results.Ok(new {csrf=token.RequestToken,user=(object?)null,permissions=Array.Empty<string>()});
        var id=MemberId(auth.Principal);
        var member=id.HasValue?await db.Members.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id.Value && x.EmailVerified):null;
        var p=member is null?new HashSet<string>():await roles.GetPermissions(member.Id,member.Email,BootstrapEmail(config));
        if(p.Count==0) return Results.Ok(new {csrf=token.RequestToken,user=(object?)null,permissions=Array.Empty<string>()});
        return Results.Ok(new {csrf=token.RequestToken,user=new {id=member!.Id,name=member.Name,email=member.Email},permissions=p.Order().ToArray()});
    }
    public static async Task<IResult?> Check(HttpContext http,string permission)
    {
        var auth=await http.AuthenticateAsync(Scheme);
        if(!auth.Succeeded || auth.Principal is null) return Results.Unauthorized();
        var id=MemberId(auth.Principal);
        if(!id.HasValue) return Results.Unauthorized();
        var db=http.RequestServices.GetRequiredService<TrainingDb>();
        var member=await db.Members.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id.Value && x.EmailVerified);
        if(member is null) return Results.Unauthorized();
        var roles=http.RequestServices.GetRequiredService<AdminRoleStore>();
        var config=http.RequestServices.GetRequiredService<IConfiguration>();
        var p=await roles.GetPermissions(member.Id,member.Email,BootstrapEmail(config));
        if(p.Count==0) return Results.Json(new {error="尚未授權後台存取"},statusCode:403);
        return (p.Contains(permission)||(permission=="questions.read" && http.Request.Path.Value?.EndsWith("/attempts",StringComparison.OrdinalIgnoreCase)==true && p.Contains("reports.read")))?null:Results.Json(new {error="沒有此功能的操作權限："+permission},statusCode:403);
    }
    public static string PermissionFor(string path,string method)
    {
        string name=path.TrimEnd('/').Split('/').LastOrDefault()??"";
        bool write=string.Equals(method,"POST",StringComparison.OrdinalIgnoreCase);
        return name switch
        {
            "overview"=>"overview.read", "courses"=>write?"courses.write":"courses.read",
            "schedules"=>write?"schedules.write":"schedules.read", "members"=>"members.read",
            "questions"=>write?"questions.write":"questions.read", "learning"=>"learning.read",
            "attempts"=>"questions.read", "announcements" or "faqs"=>write?"content.write":"content.read",
            "surveys" or "learning.csv"=>"reports.read", "audit"=>"settings.read",
            "roles" or "assignments"=>"roles.manage",_=>"roles.manage"
        };
    }
}
public sealed record AdminLoginInput(string? Email,string? Password);
public sealed record RoleUpdateInput(string Role,string[] Permissions);
public sealed record AssignRolesInput(int MemberId,string[] Roles);

public sealed class AdminRoleStore(IWebHostEnvironment env)
{
    private readonly SemaphoreSlim _mutex=new(1,1);
    private string FilePath=>Path.Combine(env.ContentRootPath,"App_Data","admin-rbac.json");
    private sealed class Data
    {
        public Dictionary<string,string[]> Roles { get; set; }=new();
        public Dictionary<string,string[]> Assignments { get; set; }=new();
    }
    private async Task<Data> Read()
    {
        if(!File.Exists(FilePath))return new Data();
        try {return JsonSerializer.Deserialize<Data>(await File.ReadAllTextAsync(FilePath))??new Data();}
        catch (JsonException) {throw new InvalidOperationException("管理員角色檔案格式損毀，已拒絕授權。請先復原備份。");}
    }
    private async Task Save(Data data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(temp,FilePath,true);
    }
    private static string[] EffectiveRole(Data data,string role) => data.Roles.TryGetValue(role,out var ps)?ps:(AdminSecurity.Defaults.GetValueOrDefault(role)??[]);
    public async Task<HashSet<string>> GetAssignedRoleNames(int id,string email,string bootstrap)
    {
        if(!string.IsNullOrWhiteSpace(bootstrap) && string.Equals(email.Trim(),bootstrap,StringComparison.OrdinalIgnoreCase))
            return new HashSet<string>(StringComparer.Ordinal) { "system_admin" };
        await _mutex.WaitAsync();
        try {
            var data=await Read();
            if(!data.Assignments.TryGetValue(id.ToString(),out var assigned))return [];
            return assigned.Where(AdminSecurity.Defaults.ContainsKey).ToHashSet(StringComparer.Ordinal);
        } finally {_mutex.Release();}
    }
    public async Task<HashSet<string>> GetPermissions(int id,string email,string bootstrap)
    {
        if(!string.IsNullOrWhiteSpace(bootstrap) && string.Equals(email.Trim(),bootstrap,StringComparison.OrdinalIgnoreCase))
            return AdminSecurity.Permissions.Keys.ToHashSet(StringComparer.Ordinal);
        await _mutex.WaitAsync();
        try {
            var data=await Read();
            if(!data.Assignments.TryGetValue(id.ToString(),out var assigned))return [];
            return assigned.Where(AdminSecurity.Defaults.ContainsKey).SelectMany(r=>EffectiveRole(data,r))
                .Where(AdminSecurity.Permissions.ContainsKey).ToHashSet(StringComparer.Ordinal);
        } finally {_mutex.Release();}
    }
    public async Task<object> ListRoles()
    {
        await _mutex.WaitAsync();
        try {
            var d=await Read();
            return new {permissions=AdminSecurity.Permissions,roles=AdminSecurity.Defaults.Keys.Select(r=>new {id=r,name=AdminSecurity.RoleNames[r],permissions=EffectiveRole(d,r)}).ToArray()};
        }finally{_mutex.Release();}
    }
    public async Task<object> ListAssignments()
    {
        await _mutex.WaitAsync();
        try {return (await Read()).Assignments;}finally{_mutex.Release();}
    }
    public async Task UpdateRole(RoleUpdateInput input)
    {
        if(!AdminSecurity.Defaults.ContainsKey(input.Role) || input.Role=="system_admin" || input.Permissions is null || input.Permissions.Any(p=>!AdminSecurity.Permissions.ContainsKey(p)))throw new ArgumentException("角色或權限設定不正確；系統管理員權限不可修改。");
        await _mutex.WaitAsync();
        try {var d=await Read();d.Roles[input.Role]=input.Permissions.Distinct().ToArray();await Save(d);}finally{_mutex.Release();}
    }
    public async Task Assign(AssignRolesInput input)
    {
        if(input.MemberId<=0 || input.Roles is null || input.Roles.Any(x=>!AdminSecurity.Defaults.ContainsKey(x)))throw new ArgumentException("角色資料不正確。");
        await _mutex.WaitAsync();
        try {var d=await Read();d.Assignments[input.MemberId.ToString()]=input.Roles.Distinct().ToArray();await Save(d);}finally{_mutex.Release();}
    }
}
