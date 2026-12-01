using System.Net.Mail;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

public static class AdminRegistration
{
    public static readonly string[] AssignableRoles = ["course_admin", "instructor", "reviewer", "support"];
    public static void MapAdminRegistration(this WebApplication app)
    {
        app.MapPost("/api/admin/auth/register", Register).RequireRateLimiting("admin-register");
        var review=app.MapGroup("/api/admin/registrations");
        review.AddEndpointFilter(async (context,next)=> {
            var http=context.HttpContext;
            var denial=await AdminSecurity.Check(http,"roles.manage");
            if(denial is not null)return denial;
            var auth=await http.AuthenticateAsync(AdminSecurity.Scheme);http.User=auth.Principal!;
            if(!await IsSuperAdmin(http))return Results.Json(new{error="僅超級管理者可審核註冊申請。"},statusCode:403);
            return await next(context);
        });
        review.MapGet("",async (TrainingDb db)=>Results.Ok(new {
            roles=AssignableRoles.Select(r=>new{id=r,name=AdminSecurity.RoleNames[r]}),
            items=await db.Members.AsNoTracking().Where(m=>m.AdminApprovalStatus!=null)
                .OrderBy(m=>m.AdminApprovalStatus=="Pending"?0:1).ThenByDescending(m=>m.RegisteredUtc)
                .Select(m=>new{m.Id,m.Name,accountName=m.LoginName,m.Email,m.RegisteredUtc,status=m.AdminApprovalStatus,role=m.AdminApprovedRole,
                    reviewedBy=m.AdminReviewedBy,reviewedUtc=m.AdminReviewedUtc,reason=m.AdminReviewNote}).ToListAsync()
        }));
        review.MapPost("/{id:int}/review",Review);
    }
    public static async Task<bool> IsSuperAdmin(HttpContext http)
    {
        var store=http.RequestServices.GetRequiredService<AdminRoleStore>();
        var config=http.RequestServices.GetRequiredService<IConfiguration>();
        var id=AdminSecurity.MemberId(http.User);
        return id.HasValue && (await store.GetAssignedRoleNames(id.Value,http.User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value??"",AdminSecurity.BootstrapEmail(config))).Contains("system_admin");
    }
    private static async Task<IResult> Register(AdminRegistrationInput input, TrainingDb db,HttpContext http,IConfiguration config)
    {
        var email=(input.Email??"").Trim().ToLowerInvariant();var name=(input.AccountName??input.Name??"").Trim();var loginName=name.ToLowerInvariant();
        if(name.Length is <1 or >80 || name.Any(char.IsWhiteSpace) || name.Any(char.IsControl) || name.Contains('@') || email.Length>254 || !MailAddress.TryCreate(email,out var address) || address.Address!=email ||
           !email.Contains('@') || input.Password is not {Length:>=10 and <=128} || string.IsNullOrWhiteSpace(input.Password))
            return Results.BadRequest(new{error="請填寫帳號名稱（1～80 字元，不含空白與 @）、有效 Email，密碼須為 10～128 個字元。"});
        if(loginName=="admin" || await db.Members.AnyAsync(m=>m.LoginName==loginName || m.Email==loginName))
            return Results.Conflict(new{error="此帳號名稱已使用或保留，請使用其他帳號名稱。"});
        // Never allow a public applicant to claim a reserved bootstrap identity.
        if(email==AdminSecurity.BootstrapEmail(config) || await db.Members.AnyAsync(m=>m.Email==email || m.LoginName==email))
            return Results.Conflict(new{error="此 Email 已註冊或保留，請登入或聯絡管理者。"});
        var member=new Member{Name=name,LoginName=loginName,Email=email,PasswordHash=Passwords.Hash(input.Password),AdminApprovalStatus="Pending"};
        await using var tx=await db.Database.BeginTransactionAsync();
        db.Members.Add(member);
        try{await db.SaveChangesAsync();}
        catch(DbUpdateException){await tx.RollbackAsync();await tx.DisposeAsync();db.ChangeTracker.Clear();if(await db.Members.AsNoTracking().AnyAsync(m=>m.LoginName==loginName))return Results.Conflict(new{error="此帳號名稱已使用，請使用其他帳號名稱。"});if(await db.Members.AsNoTracking().AnyAsync(m=>m.Email==email || m.LoginName==email))return Results.Conflict(new{error="此 Email 已註冊。"});throw;}
        var audit=PipelineEndpoints.Audit(http,"registration.submitted",null,member.Id.ToString(),"","Pending","後台帳號申請");
        audit.ActorId=null;db.PipelineAudits.Add(audit);await db.SaveChangesAsync();await tx.CommitAsync();
        return Results.Json(new{message="註冊申請已送出，待超級管理者核准後即可登入。"},statusCode:201);
    }
    private static async Task<IResult> Review(int id,AdminReviewInput input,TrainingDb db,HttpContext http)
    {
        var reason=(input.Reason??"").Trim();
        if(reason.Length>500 || (!input.Approve && reason.Length==0) || (input.Approve && !AssignableRoles.Contains(input.Role)))
            return Results.BadRequest(new{error="核准須選擇有效角色；退回須填寫原因（最多 500 字）。"});
        await using var tx=await db.Database.BeginTransactionAsync();
        var member=await db.Members.FirstOrDefaultAsync(m=>m.Id==id && m.AdminApprovalStatus!=null);
        if(member is null)return Results.NotFound();
        if(member.AdminApprovalStatus!="Pending")return Results.Conflict(new{error="此申請已審核，請重新整理清單。"});
        member.AdminApprovalStatus=input.Approve?"Approved":"Rejected";
        member.AdminApprovedRole=input.Approve?input.Role:null;
        member.AdminReviewedBy=AdminSecurity.MemberId(http.User);member.AdminReviewedUtc=DateTime.UtcNow;member.AdminReviewNote=reason;
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,input.Approve?"registration.approved":"registration.rejected",null,id.ToString(),"Pending",
            System.Text.Json.JsonSerializer.Serialize(new{status=member.AdminApprovalStatus,role=member.AdminApprovedRole}),reason));
        try{await db.SaveChangesAsync();await tx.CommitAsync();}
        catch(DbUpdateConcurrencyException){await tx.RollbackAsync();return Results.Conflict(new{error="其他管理者已完成審核，請重新整理。"});}
        return Results.Ok(new{message=input.Approve?"已核准，可使用帳號名稱或 Email 登入後台。":"已退回申請。"});
    }
}
public sealed record AdminRegistrationInput(string? Name,string? Email,string? Password,string? AccountName=null);
public sealed record AdminReviewInput(bool Approve,string? Role,string? Reason);
