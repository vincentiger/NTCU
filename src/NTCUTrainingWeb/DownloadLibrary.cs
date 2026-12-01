using System.Security.Claims;
using System.Text.Json;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

// Files are outside wwwroot; downloadable only after authorization on every request.
public static class DownloadLibrary
{
    private static readonly SemaphoreSlim Gate = new(1,1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented=true };
    private const long MaxUpload = 20L * 1024 * 1024;
    private static readonly Dictionary<string,string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"]="application/pdf",[".odt"]="application/vnd.oasis.opendocument.text",
        [".ods"]="application/vnd.oasis.opendocument.spreadsheet",
        [".odp"]="application/vnd.oasis.opendocument.presentation",
        [".docx"]="application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"]="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".pptx"]="application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".txt"]="text/plain",[".csv"]="text/csv",[".png"]="image/png",
        [".jpg"]="image/jpeg",[".jpeg"]="image/jpeg"
    };
    private static readonly Dictionary<string,string> Audience = new(StringComparer.Ordinal)
    {
        ["public"]="所有訪客",["member"]="已登入學員",["instructor"]="講師",
        ["course_admin"]="課程管理員",["support"]="行政承辦",
        ["reviewer"]="稽核人員",["system_admin"]="系統管理員"
    };
    private sealed class Item
    {
        public string Id {get;set;}="";
        public string Title {get;set;}="";
        public string Category {get;set;}="";
        public string Audience {get;set;}="public";
        public string FileName {get;set;}="";
        public long SizeBytes {get;set;}
        public DateTime CreatedUtc {get;set;}
        public string Extension {get;set;}="";
    }
    private static string Folder(IWebHostEnvironment env)=>Path.Combine(env.ContentRootPath,"App_Data","downloads");
    private static string Catalog(IWebHostEnvironment env)=>Path.Combine(Folder(env),"catalog.json");
    private static string BinaryPath(IWebHostEnvironment env,Item item)=>Path.Combine(Folder(env),"files",item.Id+item.Extension);
    private static async Task<List<Item>> Read(IWebHostEnvironment env)
    {
        if(!File.Exists(Catalog(env)))return [];
        // Fail closed on malformed catalog rather than exposing documents.
        return JsonSerializer.Deserialize<List<Item>>(await File.ReadAllTextAsync(Catalog(env)),Json) ?? [];
    }
    private static async Task Write(IWebHostEnvironment env,List<Item> items)
    {
        Directory.CreateDirectory(Folder(env));
        string temp=Catalog(env)+"."+Guid.NewGuid().ToString("N")+".tmp";
        await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(items,Json));
        File.Move(temp,Catalog(env),true);
    }
    private static object Shape(Item d)=>new
    {
        d.Id,d.Title,d.Category,d.FileName,d.SizeBytes,d.CreatedUtc,
        audience=d.Audience,audienceLabel=Audience.GetValueOrDefault(d.Audience,"限制存取")
    };
    private static async Task<(bool authenticated,HashSet<string> roles)> Access(HttpContext http,TrainingDb db,AdminRoleStore store,IConfiguration config)
    {
        bool member=http.User.Identity?.IsAuthenticated==true;
        // The administrator cookie is separate from the learner cookie.
        var admin=await http.AuthenticateAsync(AdminSecurity.Scheme);
        var roles=new HashSet<string>(StringComparer.Ordinal);
        if(admin.Succeeded && admin.Principal is not null)
        {
            var id=AdminSecurity.MemberId(admin.Principal);
            var account=id.HasValue?await AdminAccountEligibility.Members(db).AsNoTracking().FirstOrDefaultAsync(m=>m.Id==id.Value):null;
            if(account is not null)
                roles=await store.GetAssignedRoleNames(account.Id,account.Email,AdminSecurity.BootstrapEmail(config));
        }
        return (member || roles.Count>0,roles);
    }
    private static bool CanRead(string audience,(bool authenticated,HashSet<string> roles) access) =>
        audience=="public" ||
        (audience=="member" && access.authenticated) ||
        access.roles.Contains("system_admin") ||
        access.roles.Contains(audience);

    public sealed record AssistantDocument(string Title,string Content,string Url);
    public static async Task<IReadOnlyList<AssistantDocument>> AssistantDocuments(
        HttpContext http,IWebHostEnvironment env,TrainingDb db,AdminRoleStore store,IConfiguration config)
    {
        var access=await Access(http,db,store,config);
        var items=(await Read(env)).Where(x=>CanRead(x.Audience,access)).OrderByDescending(x=>x.CreatedUtc).Take(80).ToList();
        var docs=new List<AssistantDocument>();
        foreach(var item in items)
        {
            string content=$"分類：{item.Category}；文件名稱：{item.FileName}。";
            var file=BinaryPath(env,item);
            if(File.Exists(file)) content+=ExtractText(file,item.Extension);
            docs.Add(new AssistantDocument(item.Title,content,$"/api/downloads/{item.Id}/file"));
        }
        return docs;
    }
    private static string ExtractText(string path,string ext)
    {
        try
        {
            var info=new FileInfo(path);
            if(info.Length>5_000_000) return "（大型檔案目前僅搜尋標題與分類）";
            if(ext is ".txt" or ".csv")
            {
                using var reader=new StreamReader(path,Encoding.UTF8,true);
                var chars=new char[7000];var n=reader.Read(chars,0,chars.Length);
                return new string(chars,0,n);
            }
            string? part=ext switch
            {
                ".docx"=>"word/document.xml", ".pptx"=>"ppt/slides/slide1.xml",
                ".xlsx"=>"xl/sharedStrings.xml", ".odt" or ".ods" or ".odp"=>"content.xml", _=>null
            };
            if(part is null)return ""; // PDF requires a dedicated text extractor; never falsely claim full text.
            using var zip=ZipFile.OpenRead(path);
            var entries=ext==".pptx" ?zip.Entries.Where(x=>System.Text.RegularExpressions.Regex.IsMatch(x.FullName,@"^ppt/slides/slide\d+\.xml$")).Take(20).ToList()
                :zip.Entries.Where(x=>x.FullName==part).Take(1).ToList();
            var b=new StringBuilder();
            foreach(var entry in entries)
            {
                if(entry.Length>1_000_000)continue;
                using var stream=entry.Open();
                using var xmlReader=System.Xml.XmlReader.Create(stream,new System.Xml.XmlReaderSettings {
                    DtdProcessing=System.Xml.DtdProcessing.Prohibit, XmlResolver=null,
                    MaxCharactersInDocument=1_500_000, MaxCharactersFromEntities=0
                });
                var xml=XDocument.Load(xmlReader);
                foreach(var t in xml.Descendants().Where(x=>x.Name.LocalName is "t" or "p"))
                {
                    if(t.Name.LocalName=="p" && t.HasElements)continue;
                    if(!string.IsNullOrWhiteSpace(t.Value))b.Append(t.Value).Append(' ');
                    if(b.Length>=7000)break;
                }
                if(b.Length>=7000)break;
            }
            return b.Length>7000?b.ToString(0,7000):b.ToString();
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or System.Xml.XmlException or UnauthorizedAccessException or ArgumentException)
        { return "（檔案內容暫無法擷取；可搜尋檔名及分類）"; }
    }
    public static void MapPublic(WebApplication app)
    {
        app.MapGet("/api/downloads",async (HttpContext http,IWebHostEnvironment env,TrainingDb db,AdminRoleStore roles,IConfiguration config)=>
        {
            var access=await Access(http,db,roles,config);
            var items=await Read(env);
            return Results.Ok(items.Where(d=>CanRead(d.Audience,access)).OrderByDescending(d=>d.CreatedUtc).Select(Shape).ToArray());
        });
        app.MapGet("/api/downloads/{id:guid}/file",async (Guid id,HttpContext http,IWebHostEnvironment env,TrainingDb db,AdminRoleStore roles,IConfiguration config)=>
        {
            var items=await Read(env);
            var item=items.FirstOrDefault(x=>x.Id.Equals(id.ToString("N"),StringComparison.OrdinalIgnoreCase));
            if(item is null)return Results.NotFound();
            var access=await Access(http,db,roles,config);
            if(!CanRead(item.Audience,access))return access.authenticated?Results.Forbid():Results.Unauthorized();
            var path=BinaryPath(env,item);
            if(!Allowed.TryGetValue(item.Extension,out var mime)||!File.Exists(path))return Results.NotFound();
            http.Response.Headers.CacheControl="private, no-store";
            return Results.File(path,mime,fileDownloadName:item.FileName,enableRangeProcessing:false);
        });
    }
    public static void MapAdmin(RouteGroupBuilder admin)
    {
        // These endpoints are inside AdminEndpoints' centralized AdminSecurity endpoint filter.
        admin.MapGet("/downloads",async (IWebHostEnvironment env)=>Results.Ok((await Read(env)).OrderByDescending(x=>x.CreatedUtc).Select(Shape).ToArray()));
        admin.MapPost("/downloads",async (HttpContext http,IWebHostEnvironment env)=>
        {
            if(http.Request.ContentLength is > (MaxUpload+1024*1024))return Results.Json(new{error="檔案超過 20 MB 限制"},statusCode:413);
            if(!http.Request.HasFormContentType)return Results.BadRequest(new {error="請使用 multipart/form-data 上傳"});
            var form=await http.Request.ReadFormAsync();
            var file=form.Files.GetFile("file");
            var title=form["title"].ToString().Trim();
            var category=form["category"].ToString().Trim();
            var audience=form["audience"].ToString().Trim();
            if(file is null||file.Length is <=0 or > MaxUpload||string.IsNullOrWhiteSpace(title)||title.Length>120||
                string.IsNullOrWhiteSpace(category)||category.Length>60||!Audience.ContainsKey(audience))
                return Results.BadRequest(new {error="請確認檔案大小、標題、分類與使用對象"});
            var name=Path.GetFileName(file.FileName).Trim();
            var ext=Path.GetExtension(name);
            if(name.Length>180 || string.IsNullOrWhiteSpace(name)||!Allowed.ContainsKey(ext))
                return Results.BadRequest(new {error="不支援此副檔名，限 PDF、ODF、Office、文字及圖片"});
            var item=new Item{Id=Guid.NewGuid().ToString("N"),Title=title,Category=category,
                Audience=audience,FileName=name,SizeBytes=file.Length,CreatedUtc=DateTime.UtcNow,Extension=ext.ToLowerInvariant()};
            await Gate.WaitAsync();
            try
            {
                Directory.CreateDirectory(Path.Combine(Folder(env),"files"));
                var path=BinaryPath(env,item);
                await using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    await file.CopyToAsync(stream);
                try
                {
                    var items=await Read(env);items.Add(item);await Write(env,items);
                }
                catch { File.Delete(path);throw; }
                return Results.Ok(new {item.Id,message="文件已上傳並發布"});
            }
            finally {Gate.Release();}
        });
        admin.MapPost("/downloads/delete",async (DeleteDownload input,IWebHostEnvironment env)=>
        {
            await Gate.WaitAsync();
            try
            {
                var items=await Read(env);
                var item=items.FirstOrDefault(x=>x.Id==input.Id);
                if(item is null)return Results.NotFound();
                items.Remove(item);await Write(env,items);
                var path=BinaryPath(env,item);
                if(File.Exists(path))File.Delete(path);
                return Results.Ok(new {message="文件已移除"});
            }
            finally {Gate.Release();}
        });
    }
    private sealed record DeleteDownload(string Id);
}
