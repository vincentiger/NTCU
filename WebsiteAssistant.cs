using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

// Grounded website Q&A. No external AI API is called; answers always originate from visible content.
public static class WebsiteAssistant
{
    private sealed record Knowledge(string Title,string Content,string Url,string Kind);
    public sealed record Ask(string? Question);
    private static readonly (string Title,string Content,string Url)[] Guides =
    [
        ("如何註冊及登入", "在右上角點選會員登入或註冊帳號。初次註冊填寫個人資料與電子郵件後，須完成電子郵件驗證，才能用 Email 及密碼登入。忘記密碼請在登入畫面選擇忘記密碼。", "/?help=login"),
        ("如何選課與查看行事曆", "到選課專區，使用行事曆及類別、關鍵字篩選課程。點選課程名稱可查看介紹及試播影片。加入選課清單後，可以再查看或移除；正式報名必須以登入後的選課確認結果為準。", "/?help=courses"),
        ("我的課程與學習進度", "到我的課程可查看已選修內容、個人研習行事曆、觀看進度及線上測驗入口。登入後才會從個人帳號取得正式學習紀錄。", "/?help=mine"),
        ("有效觀看時數怎麼計算", "影片觀看紀錄需由平台依正常播放及有效觀看區間計算；直接拖曳快轉的跳過部分不應算入有效觀看。展示影片與試播不計入正式研習時數。", "/?help=progress"),
        ("線上測驗、重考與成績", "選修課程後，在我的課程進入線上測驗。測驗結果及是否允許重測依各課程規則辦理，可在學習數據查詢成績。", "/?help=progress"),
        ("取得研習證明", "完成課程規定的有效觀看時數與測驗條件後，於學習數據查看完成狀態及研習證明。正式證明須以核發結果為準。", "/?help=progress"),
        ("教材搜尋與檔案下載", "至下載區使用關鍵字、類別搜尋教材。部分教材需登入或具特定角色權限才能下載；助理也會檢索你有權查看的文件。", "/?help=downloads"),
        ("修改個人資料", "登入後到個人資料修改縣市、服務單位及教師類別；已完成的研習紀錄會保留。", "/?help=profile"),
        ("課程滿意度問卷", "到滿意度問卷選擇你已參與研習的課程，填寫滿意度與建議。每門課程可分別提供回饋。", "/?help=survey")
    ];
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/assistant/ask", async (Ask input,HttpContext http,TrainingDb db,IWebHostEnvironment env,AdminRoleStore roles,IConfiguration config) =>
        {
            var question=(input.Question??"").Trim();
            if(question.Length<2 || question.Length>300) return Results.BadRequest(new {error="請輸入 2 至 300 字的網站或課程問題。"});
            var candidates=new List<Knowledge>();
            candidates.AddRange(Guides.Select(x=>new Knowledge(x.Title,x.Content,x.Url,"操作指引")));
            foreach(var f in await db.Faqs.AsNoTracking().ToListAsync())
                candidates.Add(new Knowledge(f.Question,f.Answer,"/?help=faq","常見問答"));
            foreach(var a in await db.Announcements.AsNoTracking().OrderByDescending(x=>x.PublishedUtc).Take(60).ToListAsync())
                candidates.Add(new Knowledge(a.Title,a.Body,"/?help=news","公告"));
            foreach(var c in await db.Courses.AsNoTracking().Where(x=>x.Published).ToListAsync())
                candidates.Add(new Knowledge(c.Name,$"分類：{c.Category}。{c.Description}。課程要求觀看 {c.RequiredSeconds/60} 分鐘；及格分數為 {c.PassingScore} 分。","/?help=courses","課程"));
            var docs=await DownloadLibrary.AssistantDocuments(http,env,db,roles,config);
            candidates.AddRange(docs.Select(d=>new Knowledge(d.Title,d.Content,d.Url,"教材")));
            var scores=candidates.Select(x=>(item:x,score:Score(question,x)))
                .Where(x=>x.score>0).OrderByDescending(x=>x.score).Take(4).ToArray();
            if(scores.Length==0 || scores[0].score<3)
                return Results.Ok(new {answer="目前在網站操作指引、公告、課程與可存取教材中，尚未找到足以確認答案的資料。建議改用更具體的課程名稱或操作關鍵字，也可至常見問答查看。",sources=Array.Empty<object>(),method="檢索式問答"});
            // Verbatim extractive answer reduces hallucination and exposes evidence.
            var best=scores[0].item;
            var answer=best.Content.Trim();
            if(answer.Length>650) answer=Extract(answer,question);
            return Results.Ok(new {
                answer=$"根據「{best.Title}」：{answer}",
                sources=scores.Select(x=>new {title=x.item.Title,url=x.item.Url,type=x.item.Kind}).ToArray(),
                method="網站資料檢索（非生成式模型）"
            });
        }).RequireRateLimiting("assistant-ask");
    }
    private static int Score(string question,Knowledge doc)
    {
        string q=Compact(question),title=Compact(doc.Title),body=Compact(doc.Content);
        int value=0;
        if(title.Contains(q,StringComparison.Ordinal))value+=35;
        if(body.Contains(q,StringComparison.Ordinal))value+=15;
        foreach(var token in Tokens(question))
        {
            if(title.Contains(token,StringComparison.Ordinal)) value+=5;
            else if(body.Contains(token,StringComparison.Ordinal))value+=2;
        }
        return value;
    }
    private static string Compact(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[\s\p{P}\p{S}]+", "");
    private static IEnumerable<string> Tokens(string s)
    {
        s=Compact(s);var result=new HashSet<string>(StringComparer.Ordinal);
        if(s.Length>=2)for(int i=0;i<s.Length-1;i++)result.Add(s.Substring(i,2));
        foreach(Match m in Regex.Matches(s,@"[a-z0-9]{3,}"))result.Add(m.Value);
        return result;
    }
    private static string Extract(string text,string question)
    {
        var slices=Regex.Split(text,@"(?<=[。！？\n])").Where(x=>!string.IsNullOrWhiteSpace(x))
            .Select(x=>(text:x,score:Tokens(question).Count(t=>Compact(x).Contains(t,StringComparison.Ordinal))))
            .OrderByDescending(x=>x.score).Take(3).Select(x=>x.text.Trim()).ToList();
        var result=string.Join(" ",slices);
        return result.Length>650?result[..650]+"…":result;
    }
}
