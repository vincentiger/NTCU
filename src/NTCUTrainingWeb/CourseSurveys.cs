using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;

/// <summary>
/// 課程滿意度問卷：共用題目＋各課程專用題目（版本化），固定附加「整體滿意度」與「建議」。
/// FormVersion 2 為舊版固定九題；3 為依題組版本作答。
/// </summary>
public static class CourseSurveys
{
    public const int FormVersion = 2;
    public const int DynamicFormVersion = 3;
    public const int MaxQuestions = 30;
    public static readonly string[] Likert =
    [
        "本課程的教學目標明確，內容符合實際教學與研習需求。",
        "課程教材（簡報、講義或補充資料）編排清晰且具參考價值。",
        "課程難易度安排適中，有助於提升對原住民族教育議題的理解。",
        "講師講解條理分明、舉例貼切，能有效引導學習重點。",
        "線上影音播放流暢、畫質與音質清晰，操作介面易於使用。"
    ];
    public const string OverallQuestion = "您對本門課程的整體滿意度為何？";
    public const string CommentQuestion = "其他對本課程、講師或平台功能的建議（選填，500 字內）";
    // 舊版固定題（v2）的複選題，僅用於解讀舊填答。
    public static readonly string[] Benefits = ["族群文化脈絡與歷史認識","課堂教學設計與教案範例","跨文化溝通與班級經營","數位媒材與教學資源運用","其他"];
    public static readonly string[] Future = ["族語融入教學實務","全民原教校本課程設計","部落踏查與戶外教育","數位科技輔助文化教學"];
    const string BenefitsTitle = "透過本課程，您最有收穫的部分為何？";
    const string FutureTitle = "未來您希望平台開設哪類主題的研習課程？";
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    static readonly string[] Scale = ["非常不同意", "不同意", "普通", "同意", "非常同意"];

    public sealed record Question(string Key, string Type, string Title, string[] Options);
    public sealed record ScopeAnswers(int SetId, Dictionary<string, int> Answers);
    public sealed record DynamicAnswers(ScopeAnswers Shared, ScopeAnswers? Course, string Comment);
    public sealed record Answers(int[] Likert, int Overall, int[] Benefits, int[] Future, string Other, string Comment);

    public static Question[] DefaultShared => Likert.Select((t, i) => new Question("q" + (i + 1), "scale", t, [])).ToArray();
    public static Question[] Parse(string? json)
    {
        try { return JsonSerializer.Deserialize<Question[]>(json ?? "[]", Json) ?? []; } catch (JsonException) { return []; }
    }
    static string Serialize(Question[] q) => JsonSerializer.Serialize(q, Json);

    /// <summary>目前的共用題組；尚未建立時以預設五題建立第 1 版。</summary>
    public static async Task<SurveyQuestionSet> SharedAsync(TrainingDb db)
    {
        var current = await db.SurveyQuestionSets.AsNoTracking().Where(x => x.CourseId == null).OrderByDescending(x => x.Version).FirstOrDefaultAsync();
        if (current is not null) return current;
        var created = new SurveyQuestionSet { CourseId = null, Version = 1, QuestionsJson = Serialize(DefaultShared) };
        db.SurveyQuestionSets.Add(created);
        try { await db.SaveChangesAsync(); return created; }
        catch (DbUpdateException)
        {
            db.Entry(created).State = EntityState.Detached;
            return await db.SurveyQuestionSets.AsNoTracking().Where(x => x.CourseId == null).OrderByDescending(x => x.Version).FirstAsync();
        }
    }
    public static Task<SurveyQuestionSet?> CourseSetAsync(TrainingDb db, int courseId) =>
        db.SurveyQuestionSets.AsNoTracking().Where(x => x.CourseId == courseId).OrderByDescending(x => x.Version).FirstOrDefaultAsync();

    // ── 前台 ───────────────────────────────────────────────

    public static void MapLearner(IEndpointRouteBuilder app)
    {
        // 前台取得某課程目前的問卷題目（共用＋專用）。
        app.MapGet("/api/courses/{id:int}/survey-form", async (int id, TrainingDb db) =>
        {
            if (!await db.Courses.AnyAsync(c => c.Id == id)) return Results.NotFound(new { error = "找不到課程。" });
            var shared = await SharedAsync(db);
            var course = await CourseSetAsync(db, id);
            return Results.Ok(new
            {
                enabled = await IsEnabled(db, id),
                shared = new { setId = shared.Id, questions = Parse(shared.QuestionsJson) },
                course = course is null ? null : new { setId = course.Id, questions = Parse(course.QuestionsJson) },
                overall = OverallQuestion,
                comment = CommentQuestion
            });
        }).RequireAuthorization();
    }

    /// <summary>驗證依題組版本送出的作答；接受該課程（或共用）任一已發布版本，避免填寫中途改版而無法送出。</summary>
    public static async Task<(string? Error, DynamicAnswers? Result)> ValidateFormAsync(TrainingDb db, int courseId, SurveyFormInput f, string? comment)
    {
        const string stale = "問卷題目版本不正確，請重新整理頁面後再填寫。";
        var shared = f.SharedSetId is null ? null : await db.SurveyQuestionSets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == f.SharedSetId && x.CourseId == null);
        if (shared is null) return (stale, null);
        SurveyQuestionSet? course = null;
        if (f.CourseSetId is not null)
        {
            course = await db.SurveyQuestionSets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == f.CourseSetId && x.CourseId == courseId);
            if (course is null) return (stale, null);
        }
        var error = Check(Parse(shared.QuestionsJson), f.SharedAnswers, out var sa);
        if (error is not null) return (error, null);
        Dictionary<string, int>? ca = null;
        if (course is not null && (error = Check(Parse(course.QuestionsJson), f.CourseAnswers, out ca)) is not null) return (error, null);
        var text = (comment ?? "").Trim();
        if (text.Length > 500) return ("建議請在 500 字以內。", null);
        return (null, new DynamicAnswers(new(shared.Id, sa), course is null ? null : new(course.Id, ca!), text));
    }

    static string? Check(Question[] questions, Dictionary<string, int>? input, out Dictionary<string, int> clean)
    {
        clean = [];
        input ??= [];
        foreach (var q in questions)
        {
            var title = q.Title.Length > 20 ? q.Title[..20] + "…" : q.Title;
            if (!input.TryGetValue(q.Key, out var v)) return $"請完成「{title}」。";
            if (q.Type == "scale" ? v is < 1 or > 5 : v < 0 || v >= q.Options.Length) return $"「{title}」的答案不正確。";
            clean[q.Key] = v;
        }
        return null;
    }

    public static string SerializeDynamic(DynamicAnswers a) => JsonSerializer.Serialize(a, Json);
    static DynamicAnswers? ReadDynamic(SurveyResponse s)
    {
        if (s.FormVersion != DynamicFormVersion) return null;
        try { return JsonSerializer.Deserialize<DynamicAnswers>(s.AnswersJson, Json); } catch (JsonException) { return null; }
    }

    // ── 舊版固定九題（v2）相容 ────────────────────────────

    /// <summary>驗證舊版前台送出的固定九題作答；回傳錯誤訊息或 null。</summary>
    public static string? Validate(SurveyAnswersInput? a, int rating, out Answers? result)
    {
        result = null;
        if (a is null) return "請完成問卷必填題目。";
        int[] likert = [a.Q1, a.Q2, a.Q3, a.Q4, a.Q5];
        if (likert.Any(x => x is < 1 or > 5) || rating is < 1 or > 5) return "第 1 至第 6 題請選擇 1～5 分。";
        int[] benefits = (a.Q7 ?? []).Distinct().Order().ToArray(), future = (a.Q8 ?? []).Distinct().Order().ToArray();
        if (benefits.Length == 0) return "第 7 題至少選擇一項。";
        if (benefits.Any(x => x < 0 || x >= Benefits.Length) || future.Any(x => x < 0 || x >= Future.Length)) return "複選題選項不正確。";
        string other = (a.Other ?? "").Trim(), comment = (a.Comment ?? "").Trim();
        if (other.Length > 80) return "其他說明請在 80 字以內。";
        if (comment.Length > 500) return "建議請在 500 字以內。";
        result = new Answers(likert, rating, benefits, future, other, comment);
        return null;
    }

    public static string Serialize(Answers a) => JsonSerializer.Serialize(a, Json);

    /// <summary>讀取舊版固定九題作答；壓縮於 Comment 的 [問卷v2] 標記一併解析。</summary>
    public static Answers? Read(SurveyResponse s)
    {
        if (s.FormVersion == DynamicFormVersion) return null;
        if (!string.IsNullOrWhiteSpace(s.AnswersJson))
        {
            try
            {
                var a = JsonSerializer.Deserialize<Answers>(s.AnswersJson, Json);
                if (a?.Likert is not null) return a with { Benefits = a.Benefits ?? [], Future = a.Future ?? [], Other = a.Other ?? "", Comment = a.Comment ?? "" };
            }
            catch (JsonException) { }
        }
        var m = Regex.Match(s.Comment ?? "", @"^\[問卷v2\] Q1-([\d,]*) \| 收穫:([\d,]*) \| 未來:([\d,]*) \| 其他:(.*?) \| 建議:(.*)$", RegexOptions.Singleline);
        if (!m.Success) return null;
        static int[] Nums(string v) => v.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var n) ? n : -1).ToArray();
        var q = Nums(m.Groups[1].Value);
        if (q.Length < 6) return null;
        return new Answers(q[..5], q[5], Nums(m.Groups[2].Value), Nums(m.Groups[3].Value), m.Groups[4].Value, m.Groups[5].Value);
    }

    /// <summary>學員留下的建議文字。</summary>
    public static string CommentOf(SurveyResponse s) => s.FormVersion == DynamicFormVersion ? s.Comment ?? "" : Read(s)?.Comment ?? s.Comment ?? "";

    public static async Task<bool> IsEnabled(TrainingDb db, int courseId) =>
        !await db.CourseSurveySettings.AnyAsync(x => x.CourseId == courseId && !x.Enabled);

    // ── 統計 ──────────────────────────────────────────────

    /// <summary>一筆填答中的單一題目作答。Type：scale / single / multi / text。</summary>
    sealed record Item(string Scope, string Type, string Title, string[] Options, int Value, int[] Values, string Text)
    {
        public string Key => $"{Scope}|{Type}|{Title}|{string.Join('\u001f', Options)}";
        public string Display => Type switch
        {
            "scale" => Value is >= 1 and <= 5 ? $"{Value} 分（{Scale[Value - 1]}）" : "",
            "single" => Value >= 0 && Value < Options.Length ? Options[Value] : "",
            "multi" => string.Join("、", Values.Where(i => i >= 0 && i < Options.Length).Select(i => Options[i])),
            _ => Text
        };
    }

    static List<Item> Items(SurveyResponse s, IReadOnlyDictionary<int, Question[]> sets)
    {
        var list = new List<Item>();
        var d = ReadDynamic(s);
        if (d is not null)
        {
            void Add(string scope, ScopeAnswers? a)
            {
                if (a?.Answers is null || !sets.TryGetValue(a.SetId, out var qs)) return;
                foreach (var q in qs)
                    if (a.Answers.TryGetValue(q.Key, out var v)) list.Add(new(scope, q.Type, q.Title, q.Options, v, [], ""));
            }
            Add("shared", d.Shared); Add("course", d.Course);
            return list;
        }
        var old = Read(s);
        if (old is null) return list;
        for (var i = 0; i < Math.Min(5, old.Likert.Length); i++) list.Add(new("shared", "scale", Likert[i], [], old.Likert[i], [], ""));
        list.Add(new("legacy", "multi", BenefitsTitle, Benefits, 0, old.Benefits, ""));
        if (!string.IsNullOrWhiteSpace(old.Other)) list.Add(new("legacy", "text", "收穫－其他說明", [], 0, [], old.Other));
        list.Add(new("legacy", "multi", FutureTitle, Future, 0, old.Future, ""));
        return list;
    }

    sealed class Group(string key, string scope, string type, string title, string[] options, bool current)
    {
        public readonly string Key = key, Scope = scope, Type = type, Title = title;
        public readonly string[] Options = options;
        public readonly bool Current = current;
        public readonly List<Item> Items = [];
        public object Summary()
        {
            var values = Items.Select(x => x.Value).ToList();
            int[] distribution = Type switch
            {
                "scale" => Enumerable.Range(1, 5).Select(n => values.Count(v => v == n)).ToArray(),
                "single" => Options.Select((_, i) => values.Count(v => v == i)).ToArray(),
                "multi" => Options.Select((_, i) => Items.Count(x => x.Values.Contains(i))).ToArray(),
                _ => []
            };
            return new
            {
                scope = Scope, type = Type, title = Title, options = Options, current = Current, count = Items.Count,
                average = Type == "scale" && values.Count > 0 ? Math.Round(values.Average(), 2) : (double?)null,
                distribution,
                texts = Type == "text" ? Items.Select(x => x.Text).ToArray() : null
            };
        }
    }

    sealed record Analysis(object Course, List<Row> Rows, List<Group> Groups, Dictionary<int, List<Item>> ItemsByResponse);

    static async Task<Analysis?> Analyze(TrainingDb db, int courseId)
    {
        var course = await db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => new { c.Id, c.Code, c.Name }).FirstOrDefaultAsync();
        if (course is null) return null;
        var rows = await Responses(db, courseId);
        var shared = await SharedAsync(db);
        var courseSet = await CourseSetAsync(db, courseId);
        var ids = new HashSet<int> { shared.Id };
        if (courseSet is not null) ids.Add(courseSet.Id);
        foreach (var d in rows.Select(r => ReadDynamic(r.Response)))
        {
            if (d?.Shared is not null) ids.Add(d.Shared.SetId);
            if (d?.Course is not null) ids.Add(d.Course.SetId);
        }
        var idList = ids.ToList();
        var sets = (await db.SurveyQuestionSets.AsNoTracking().Where(x => idList.Contains(x.Id)).ToListAsync()).ToDictionary(x => x.Id, x => Parse(x.QuestionsJson));
        var groups = new List<Group>();
        var byKey = new Dictionary<string, Group>();
        Group Ensure(Item i, bool current)
        {
            if (!byKey.TryGetValue(i.Key, out var g)) { groups.Add(g = new Group(i.Key, i.Scope, i.Type, i.Title, i.Options, current)); byKey[i.Key] = g; }
            return g;
        }
        // 目前版本的題目先列（即使尚無人作答），再接舊版本才有的題目。
        foreach (var q in sets.GetValueOrDefault(shared.Id) ?? []) Ensure(new("shared", q.Type, q.Title, q.Options, 0, [], ""), true);
        if (courseSet is not null) foreach (var q in sets.GetValueOrDefault(courseSet.Id) ?? []) Ensure(new("course", q.Type, q.Title, q.Options, 0, [], ""), true);
        var itemsByResponse = new Dictionary<int, List<Item>>();
        foreach (var r in rows)
        {
            var items = Items(r.Response, sets);
            itemsByResponse[r.Response.Id] = items;
            foreach (var i in items) Ensure(i, false).Items.Add(i);
        }
        return new Analysis(course, rows, groups, itemsByResponse);
    }

    static string ScopeLabel(string scope) => scope switch { "course" => "專用", "legacy" => "舊版", _ => "共用" };

    // ── 後台 ──────────────────────────────────────────────

    public static void MapAdmin(RouteGroupBuilder admin)
    {
        // 課程問卷總覽：啟用狀態、專用題數、填答數、整體平均。
        admin.MapGet("/survey-overview", async (TrainingDb db) =>
        {
            var disabled = await db.CourseSurveySettings.Where(x => !x.Enabled).Select(x => x.CourseId).ToListAsync();
            var stats = await db.SurveyResponses.GroupBy(x => x.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count(), Avg = g.Average(x => (double)x.Rating), Last = g.Max(x => x.SubmittedUtc) }).ToListAsync();
            var requires = await db.CourseRules.GroupBy(x => x.CourseId)
                .Select(g => g.OrderByDescending(x => x.Version).Select(x => new { x.CourseId, x.RequireSurvey }).First()).ToListAsync();
            var courseSets = (await db.SurveyQuestionSets.AsNoTracking().Where(x => x.CourseId != null).ToListAsync())
                .GroupBy(x => x.CourseId!.Value).ToDictionary(g => g.Key, g => Parse(g.OrderByDescending(x => x.Version).First().QuestionsJson).Length);
            var courses = await db.Courses.AsNoTracking().Where(c => !c.Archived || stats.Select(s => s.CourseId).Contains(c.Id))
                .OrderByDescending(c => c.Id).Select(c => new { c.Id, c.Code, c.Name, c.Published, c.Archived }).ToListAsync();
            return courses.Select(c =>
            {
                var s = stats.FirstOrDefault(x => x.CourseId == c.Id);
                return new
                {
                    c.Id, c.Code, c.Name, c.Published, c.Archived,
                    enabled = !disabled.Contains(c.Id),
                    requireSurvey = requires.FirstOrDefault(r => r.CourseId == c.Id)?.RequireSurvey ?? false,
                    courseQuestions = courseSets.GetValueOrDefault(c.Id),
                    responses = s?.Count ?? 0,
                    average = s is null ? (double?)null : Math.Round(s.Avg, 2),
                    lastSubmittedUtc = s?.Last
                };
            });
        });

        // 題目設計：讀取共用（不帶 courseId）或某課程的專用題目。
        admin.MapGet("/survey-form", async (int? courseId, TrainingDb db) =>
        {
            object? course = null;
            if (courseId is not null)
            {
                course = await db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => new { c.Id, c.Code, c.Name }).FirstOrDefaultAsync();
                if (course is null) return Results.NotFound(new { error = "找不到課程。" });
            }
            var shared = await SharedAsync(db);
            var set = courseId is null ? shared : await CourseSetAsync(db, courseId.Value);
            var responses = courseId is null ? await db.SurveyResponses.CountAsync() : await db.SurveyResponses.CountAsync(x => x.CourseId == courseId);
            return Results.Ok(new
            {
                course,
                version = set?.Version ?? 0,
                updatedUtc = set?.CreatedUtc,
                questions = set is null ? Array.Empty<Question>() : Parse(set.QuestionsJson),
                shared = Parse(shared.QuestionsJson),
                sharedVersion = shared.Version,
                overall = OverallQuestion,
                comment = CommentQuestion,
                responses
            });
        });

        // 題目設計：發布新版本（不覆寫舊版本，舊填答維持當時題目）。
        admin.MapPost("/survey-form", async (SurveyFormDesignInput input, TrainingDb db, HttpContext http) =>
        {
            if (input.CourseId is not null && !await db.Courses.AnyAsync(c => c.Id == input.CourseId)) return Results.NotFound(new { error = "找不到課程。" });
            var error = Normalize(input.Questions, out var questions);
            if (error is not null) return Results.BadRequest(new { error });
            var latest = input.CourseId is null ? await SharedAsync(db) : await CourseSetAsync(db, input.CourseId.Value);
            var currentVersion = latest?.Version ?? 0;
            const string conflict = "題目已被其他管理者更新，請重新載入後再編輯。";
            if (input.Version != currentVersion) return Results.Conflict(new { error = conflict });
            var json = Serialize(questions);
            if ((latest is not null && latest.QuestionsJson == json) || (latest is null && questions.Length == 0))
                return Results.Ok(new { message = "題目沒有變更，未產生新版本。", version = currentVersion });
            db.SurveyQuestionSets.Add(new SurveyQuestionSet { CourseId = input.CourseId, Version = currentVersion + 1, QuestionsJson = json, CreatedBy = AdminSecurity.MemberId(http.User) });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.Conflict(new { error = conflict }); }
            await AdminEndpoints.Audit(http, "滿意度問卷題目", $"{(input.CourseId is null ? "共用題目" : "courseId=" + input.CourseId)}; 第 {currentVersion + 1} 版; {questions.Length} 題");
            return Results.Ok(new { message = $"已發布第 {currentVersion + 1} 版題目。", version = currentVersion + 1 });
        });

        // 單一課程逐題統計與填答列表。
        admin.MapGet("/survey-results", async (int courseId, TrainingDb db) =>
        {
            var a = await Analyze(db, courseId);
            if (a is null) return Results.NotFound(new { error = "找不到課程。" });
            var ratings = a.Rows.Select(r => r.Response.Rating).Where(x => x is >= 1 and <= 5).ToList();
            return Results.Ok(new
            {
                course = a.Course,
                total = a.Rows.Count,
                unstructured = a.Rows.Count(r => a.ItemsByResponse[r.Response.Id].Count == 0),
                overall = new
                {
                    title = OverallQuestion, count = ratings.Count,
                    average = ratings.Count == 0 ? (double?)null : Math.Round(ratings.Average(), 2),
                    distribution = Enumerable.Range(1, 5).Select(n => ratings.Count(x => x == n)).ToArray()
                },
                questions = a.Groups.Where(g => g.Current || g.Items.Count > 0).Select(g => g.Summary()),
                // 整體滿意度每日趨勢（臺灣時間 UTC+8，無日光節約）。
                trend = a.Rows.Where(r => r.Response.Rating is >= 1 and <= 5)
                    .GroupBy(r => r.Response.SubmittedUtc.AddHours(8).Date)
                    .OrderBy(g => g.Key)
                    .Select(g => new { date = g.Key.ToString("yyyy-MM-dd"), count = g.Count(), average = Math.Round(g.Average(r => r.Response.Rating), 2) }),
                responses = a.Rows.Select(r => new
                {
                    r.Response.Id, member = r.Member, organization = r.Organization, rating = r.Response.Rating, r.Response.SubmittedUtc,
                    answers = a.ItemsByResponse[r.Response.Id].Select(i => new { scope = i.Scope, title = i.Title, text = i.Display }),
                    comment = CommentOf(r.Response)
                })
            });
        });

        admin.MapGet("/survey-results.csv", async (int courseId, TrainingDb db, HttpContext http) =>
        {
            var a = await Analyze(db, courseId);
            if (a is null) return Results.NotFound(new { error = "找不到課程。" });
            static string Cell(object? v)
            {
                var s = Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
                if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s; // 防 CSV 公式注入
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            }
            var columns = a.Groups.Where(g => g.Items.Count > 0).ToList();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", new[] { "填答編號", "學員", "服務單位", "送出時間(台灣)" }
                .Concat(columns.Select(g => $"[{ScopeLabel(g.Scope)}] {g.Title}")).Concat([OverallQuestion, "建議"]).Select(Cell)));
            var tz = TaipeiZone();
            foreach (var r in a.Rows)
            {
                var items = a.ItemsByResponse[r.Response.Id];
                var cells = new List<object?> { r.Response.Id, r.Member, r.Organization, TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(r.Response.SubmittedUtc, DateTimeKind.Utc), tz).ToString("yyyy-MM-dd HH:mm") };
                cells.AddRange(columns.Select(g => (object?)(items.FirstOrDefault(i => i.Key == g.Key)?.Display ?? "")));
                cells.Add(r.Response.Rating);
                cells.Add(CommentOf(r.Response));
                sb.AppendLine(string.Join(",", cells.Select(Cell)));
            }
            await AdminEndpoints.Audit(http, "滿意度問卷匯出", $"courseId={courseId}");
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            var code = (await db.Courses.Where(c => c.Id == courseId).Select(c => c.Code).FirstOrDefaultAsync()) ?? courseId.ToString();
            return Results.File(bytes, "text/csv; charset=utf-8", $"survey-{code}.csv");
        });

        // 各課啟用／停用問卷。
        admin.MapPost("/survey-enabled", async (SurveyEnabledInput input, TrainingDb db, HttpContext http) =>
        {
            var course = await db.Courses.FindAsync(input.CourseId);
            if (course is null) return Results.NotFound(new { error = "找不到課程。" });
            if (!input.Enabled)
            {
                var requires = await db.CourseRules.Where(x => x.CourseId == input.CourseId).OrderByDescending(x => x.Version).Select(x => (bool?)x.RequireSurvey).FirstOrDefaultAsync() ?? false;
                if (requires) return Results.BadRequest(new { error = "此課程的通過條件要求填寫問卷，請先於課程管理調整通過條件後再停用。" });
            }
            var setting = await db.CourseSurveySettings.FindAsync(input.CourseId);
            if (setting is null) db.CourseSurveySettings.Add(setting = new CourseSurveySetting { CourseId = input.CourseId });
            bool before = setting.Enabled;
            setting.Enabled = input.Enabled; setting.UpdatedUtc = DateTime.UtcNow; setting.UpdatedBy = AdminSecurity.MemberId(http.User);
            await db.SaveChangesAsync();
            await AdminEndpoints.Audit(http, "滿意度問卷開關", $"courseId={input.CourseId}; {(before ? "啟用" : "停用")} → {(input.Enabled ? "啟用" : "停用")}");
            return Results.Ok(new { message = input.Enabled ? "已啟用此課程的滿意度問卷。" : "已停用此課程的滿意度問卷。" });
        });
    }

    /// <summary>檢查並整理後台送出的題目；題目 key 保留（供草稿對應），不合法或重複則重新產生。</summary>
    public static string? Normalize(SurveyQuestionInput[]? input, out Question[] result)
    {
        result = [];
        var list = new List<Question>();
        var keys = new HashSet<string>();
        input ??= [];
        if (input.Length > MaxQuestions) return $"題目最多 {MaxQuestions} 題。";
        for (var i = 0; i < input.Length; i++)
        {
            var q = input[i];
            var n = i + 1;
            var type = (q.Type ?? "").Trim();
            if (type is not ("scale" or "single")) return $"第 {n} 題的題型不正確。";
            var title = (q.Title ?? "").Trim();
            if (title.Length == 0) return $"第 {n} 題請輸入題目。";
            if (title.Length > 200) return $"第 {n} 題題目請在 200 字以內。";
            string[] options = [];
            if (type == "single")
            {
                options = (q.Options ?? []).Select(x => (x ?? "").Trim()).Where(x => x.Length > 0).ToArray();
                if (options.Length is < 2 or > 10) return $"第 {n} 題（單選）請設定 2～10 個選項。";
                if (options.Any(x => x.Length > 80)) return $"第 {n} 題的選項請在 80 字以內。";
                if (options.Distinct().Count() != options.Length) return $"第 {n} 題有重複的選項。";
            }
            var key = (q.Key ?? "").Trim();
            if (!Regex.IsMatch(key, "^[a-z0-9_-]{1,24}$") || !keys.Add(key))
            {
                do key = "k" + Guid.NewGuid().ToString("N")[..8]; while (!keys.Add(key));
            }
            list.Add(new Question(key, type, title, options));
        }
        result = list.ToArray();
        return null;
    }

    sealed record Row(SurveyResponse Response, string Member, string Organization);
    static async Task<List<Row>> Responses(TrainingDb db, int courseId) =>
        await (from s in db.SurveyResponses.AsNoTracking() join m in db.Members on s.MemberId equals m.Id
               where s.CourseId == courseId orderby s.SubmittedUtc descending
               select new Row(s, m.Name, m.Organization)).ToListAsync();

    static TimeZoneInfo TaipeiZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei"); }
    }
}

public sealed record SurveyAnswersInput(int Q1, int Q2, int Q3, int Q4, int Q5, int[]? Q7, int[]? Q8, string? Other, string? Comment);
public sealed record SurveyFormInput(int? SharedSetId, Dictionary<string, int>? SharedAnswers, int? CourseSetId, Dictionary<string, int>? CourseAnswers);
public sealed record SurveyEnabledInput(int CourseId, bool Enabled);
public sealed record SurveyQuestionInput(string? Key, string? Type, string? Title, string[]? Options);
public sealed record SurveyFormDesignInput(int? CourseId, int Version, SurveyQuestionInput[]? Questions);
