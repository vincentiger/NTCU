using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace NTCUTrainingWeb;

// 學員授權：自行註冊 → Email 驗證 + 管理者核可 → 可登入；可停權（立即失效）與復權。
public static class LearnerAccounts
{
    public static readonly Dictionary<string,string> SuspendReasons = new()
    {
        ["violation"]="違反平台使用規範",
        ["identity"]="註冊資料不實或冒用身分",
        ["security"]="帳號安全疑慮（疑似遭盜用或共用）",
        ["other"]="其他"
    };
    static string CacheKey(int id)=>"learner-status:"+id;

    // 登入時的授權檢查；回傳 null 代表可登入。
    public static string? LoginDenial(Member m) => m.LearnerStatus switch
    {
        LearnerStatuses.Approved => null,
        LearnerStatuses.Pending => "帳號尚待管理者核可，核可後即可登入。",
        LearnerStatuses.Rejected => "註冊申請未通過"+(string.IsNullOrWhiteSpace(m.LearnerStatusReason)?"":"："+m.LearnerStatusReason)+"。如有疑問請聯絡承辦單位。",
        LearnerStatuses.Suspended => "帳號已停權"+(string.IsNullOrWhiteSpace(m.LearnerStatusReason)?"":"："+m.LearnerStatusReason)+"。如有疑問請聯絡承辦單位。",
        _ => "帳號狀態異常，請聯絡承辦單位。"
    };

    // 每個請求都確認學員仍為已授權；停權後既有登入立即失效（狀態快取 30 秒，變更時清除）。
    public static async Task ValidatePrincipal(CookieValidatePrincipalContext ctx)
    {
        if(!int.TryParse(ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier),out var id))return;
        var cache=ctx.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
        if(!cache.TryGetValue(CacheKey(id),out string? status))
        {
            var db=ctx.HttpContext.RequestServices.GetRequiredService<TrainingDb>();
            status=await db.Members.AsNoTracking().Where(m=>m.Id==id).Select(m=>m.LearnerStatus).FirstOrDefaultAsync()??"";
            cache.Set(CacheKey(id),status,TimeSpan.FromSeconds(30));
        }
        if(status!=LearnerStatuses.Approved){ctx.RejectPrincipal();await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);}
    }

    public static void MapAdmin(RouteGroupBuilder admin)
    {
        // 待核可與未通過的學員註冊（供「角色與稽核」審核）。
        admin.MapGet("/learner-registrations",async (TrainingDb db)=>await db.Members.AsNoTracking()
            .Where(m=>m.AdminApprovalStatus==null&&(m.LearnerStatus==LearnerStatuses.Pending||m.LearnerStatus==LearnerStatuses.Rejected))
            .OrderBy(m=>m.LearnerStatus==LearnerStatuses.Pending?0:1).ThenByDescending(m=>m.RegisteredUtc).Take(300)
            .Select(m=>new{m.Id,m.Name,m.Email,m.County,m.Organization,m.TeacherCategory,m.EmailVerified,m.RegisteredUtc,status=m.LearnerStatus,reason=m.LearnerStatusReason,statusUtc=m.LearnerStatusUtc})
            .ToListAsync());
        admin.MapPost("/learner-review",async (LearnerReviewInput input,TrainingDb db,HttpContext http,IMemoryCache cache)=>{
            var reason=(input.Reason??"").Trim();
            if(reason.Length>500||(!input.Approve&&reason.Length==0))return Results.BadRequest(new{error="退回時請填寫原因（最多 500 字）。"});
            var m=await db.Members.FirstOrDefaultAsync(x=>x.Id==input.MemberId&&x.AdminApprovalStatus==null);
            if(m is null)return Results.NotFound(new{error="找不到此學員。"});
            var allowed=input.Approve?m.LearnerStatus is LearnerStatuses.Pending or LearnerStatuses.Rejected:m.LearnerStatus==LearnerStatuses.Pending;
            if(!allowed)return Results.Conflict(new{error="此帳號狀態已變更，請重新整理清單。"});
            return await Change(db,http,cache,m,input.Approve?LearnerStatuses.Approved:LearnerStatuses.Rejected,input.Approve?(reason.Length>0?reason:null):reason,
                input.Approve?"learner.approved":"learner.rejected",input.Approve?"已核可，學員完成 Email 驗證後即可登入。":"已退回註冊申請。");
        });
        admin.MapPost("/learner-status",async (LearnerStatusInput input,TrainingDb db,HttpContext http,IMemoryCache cache,AdminRoleStore roles,IConfiguration config)=>{
            var m=await db.Members.FirstOrDefaultAsync(x=>x.Id==input.MemberId&&x.AdminApprovalStatus==null);
            if(m is null)return Results.NotFound(new{error="找不到此學員。"});
            if((await roles.AssignedMemberIds()).Staff.Contains(m.Id)||string.Equals(m.Email.Trim(),AdminSecurity.BootstrapEmail(config),StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new{error="後台管理帳號不可在學員管理停權。"});
            var note=(input.Note??"").Trim();
            if(note.Length>400)return Results.BadRequest(new{error="說明最多 400 字。"});
            if(input.Suspend)
            {
                if(m.LearnerStatus!=LearnerStatuses.Approved)return Results.Conflict(new{error="只有已授權的學員可以停權，請重新整理清單。"});
                if(input.ReasonCode is null||!SuspendReasons.TryGetValue(input.ReasonCode,out var label))return Results.BadRequest(new{error="請選擇停權原因。"});
                if(input.ReasonCode=="other"&&note.Length==0)return Results.BadRequest(new{error="選擇「其他」時請填寫停權原因。"});
                var reason=input.ReasonCode=="other"?note:(note.Length>0?label+"："+note:label);
                var result=await Change(db,http,cache,m,LearnerStatuses.Suspended,reason,"learner.suspended","已停權，該學員目前的登入已失效。");
                await db.PlaybackGrants.Where(x=>x.UserId==m.Id&&x.IsLearner).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));
                return result;
            }
            if(m.LearnerStatus!=LearnerStatuses.Suspended)return Results.Conflict(new{error="此學員目前未停權，請重新整理清單。"});
            return await Change(db,http,cache,m,LearnerStatuses.Approved,note.Length>0?note:null,"learner.restored","已復權，學員可以重新登入。");
        });
    }

    static async Task<IResult> Change(TrainingDb db,HttpContext http,IMemoryCache cache,Member m,string status,string? reason,string action,string message)
    {
        var before=m.LearnerStatus;
        m.LearnerStatus=status;m.LearnerStatusReason=reason;m.LearnerStatusBy=AdminSecurity.MemberId(http.User);m.LearnerStatusUtc=DateTime.UtcNow;
        db.PipelineAudits.Add(PipelineEndpoints.Audit(http,action,null,"member:"+m.Id,before,status,reason??""));
        try{await db.SaveChangesAsync();}
        catch(DbUpdateConcurrencyException){return Results.Conflict(new{error="其他管理者已變更此帳號，請重新整理。"});}
        cache.Remove(CacheKey(m.Id));
        return Results.Ok(new{message,status});
    }
}
public sealed record LearnerReviewInput(int MemberId,bool Approve,string? Reason);
public sealed record LearnerStatusInput(int MemberId,bool Suspend,string? ReasonCode,string? Note);
