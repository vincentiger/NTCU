using Microsoft.EntityFrameworkCore;
namespace NTCUTrainingWeb;
public static class AdminSetup
{
    public static async Task ConfigureDevelopmentAsync(IServiceProvider services,string email,string login,string password)
    {
        if(!services.GetRequiredService<IWebHostEnvironment>().IsDevelopment())throw new InvalidOperationException("Development account configuration is only available in Development.");
        email=email.Trim().ToLowerInvariant();login=login.Trim().ToLowerInvariant();
        if(!System.Net.Mail.MailAddress.TryCreate(email,out _) || !System.Text.RegularExpressions.Regex.IsMatch(login,"^[a-z][a-z0-9_-]{2,79}$") || password.Length is <4 or >128)
            throw new ArgumentException("Provide valid setup email, login alias and password.");
        using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();var roles=scope.ServiceProvider.GetRequiredService<AdminRoleStore>();
        var member=await db.Members.SingleOrDefaultAsync(m=>m.Email==email)??throw new InvalidOperationException("Provision the administrator first.");
        if(!(await roles.GetAssignedRoleNames(member.Id,member.Email,AdminSecurity.BootstrapEmail(services.GetRequiredService<IConfiguration>()))).Contains("system_admin"))
            throw new InvalidOperationException("Only an existing superadministrator can receive this development alias.");
        member.LoginName=login;member.Name="超級管理者";member.PasswordHash=Passwords.Hash(password);
        db.PipelineAudits.Add(new(){ActorId=member.Id,Action="admin.development_configured",Target=member.Id.ToString(),Reason="Explicit local development account configuration",After=login});
        await db.SaveChangesAsync();Console.WriteLine("Development administrator login configured.");
    }
    public static async Task CreateAsync(IServiceProvider services)
    {
        var email=(Environment.GetEnvironmentVariable("NTCU_SETUP_EMAIL")??"").Trim().ToLowerInvariant();
        var password=Environment.GetEnvironmentVariable("NTCU_SETUP_PASSWORD")??"";
        if(!System.Net.Mail.MailAddress.TryCreate(email,out _) || password.Length<12)throw new InvalidOperationException("Provide NTCU_SETUP_EMAIL and NTCU_SETUP_PASSWORD (12+ characters) for local account setup.");
        using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();
        if(await db.Members.AnyAsync(m=>m.Email==email))throw new InvalidOperationException("Account already exists. No password or permissions were changed.");
        var member=new Member{Email=email,Name="管理員",EmailVerified=true,PasswordHash=Passwords.Hash(password)};
        db.Members.Add(member);await db.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<AdminRoleStore>().Assign(new(member.Id,["system_admin"]));
        db.PipelineAudits.Add(new(){ActorId=member.Id,Action="admin.provisioned",Target=member.Id.ToString(),Reason="Explicit local CLI setup",After="system_admin"});await db.SaveChangesAsync();
        Console.WriteLine("Administrator created. Sign in through /admin/login.html.");
    }
}
