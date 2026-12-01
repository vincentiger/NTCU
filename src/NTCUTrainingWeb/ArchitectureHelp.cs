using System.Text;
using Microsoft.AspNetCore.Authentication;

namespace NTCUTrainingWeb;

public static class ArchitectureHelp
{
    public static void MapArchitectureHelp(this WebApplication app)
    {
        var group=app.MapGroup("/api/admin/help");
        group.AddEndpointFilter(async(context,next)=>{
            var http=context.HttpContext;
            http.Response.Headers.CacheControl="no-store";
            var denial=await AdminSecurity.Check(http,"roles.manage");
            if(denial is not null)return denial;
            var auth=await http.AuthenticateAsync(AdminSecurity.Scheme);http.User=auth.Principal!;
            if(!await AdminRegistration.IsSuperAdmin(http))return Results.Json(new{error="僅超級管理者可以閱讀系統說明。"},statusCode:403);
            return await next(context);
        });
        group.MapGet("/architecture",()=>Results.Ok(new{markdown=ReadMarkdown()}));
        group.MapGet("/threads.png",()=>Results.Stream(
            typeof(ArchitectureHelp).Assembly.GetManifestResourceStream("NTCU.Threads.png")
                ?? throw new InvalidOperationException("Architecture image is missing."),"image/png"));
        group.MapGet("/architecture.md",()=>Results.File(Encoding.UTF8.GetBytes(ReadMarkdown()),"text/markdown; charset=utf-8","NTCU-LMS-six-layers.md"));
    }
    private static string ReadMarkdown()
    {
        using var stream=typeof(ArchitectureHelp).Assembly.GetManifestResourceStream("NTCU.Architecture.md")
            ?? throw new InvalidOperationException("Architecture documentation is missing.");
        using var reader=new StreamReader(stream,Encoding.UTF8);return reader.ReadToEnd();
    }
}
