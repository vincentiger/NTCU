using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace NTCUTrainingWeb;
public static class Seed
{
    public static async Task RunAsync(TrainingDb db)
    {
        if (await db.Courses.AnyAsync()) return;
        db.Announcements.AddRange(
            new Announcement { Title="115 學年度線上研習課程開放選修", Body="歡迎使用原住民族教育師資研習平台。完成電子郵件驗證後，即可瀏覽、選修課程。", PublishedUtc=DateTime.UtcNow.AddDays(-2)},
            new Announcement { Title="學習時數與測驗紀錄說明", Body="每門課程獨立紀錄有效觀看秒數；學習成果與測驗成績可至「學習數據」查詢。", PublishedUtc=DateTime.UtcNow.AddDays(-1)});
        db.Faqs.AddRange(
            new Faq { Question="第一次使用網站，如何註冊？", Answer="點選會員註冊、填寫資料並完成電子郵件驗證，再使用電子郵件與密碼登入。" },
            new Faq { Question="影片快轉是否計入觀看時數？", Answer="不會。學習時數由後端依連續觀看區間與時間檢核累計，不以影片播放進度直接計算。" },
            new Faq { Question="線上測驗可以重做嗎？", Answer="本展示站可重複施測，並保留最高成績。正式課程的重測規則依核定設定。" },
            new Faq { Question="忘記密碼怎麼辦？", Answer="至登入畫面點選忘記密碼，透過註冊信箱收到的重設連結設定新密碼。" });
        var sample = new Course { Name="原住民族教育入門（互動展示）",Category="原住民族教育",Description="可實際播放短片、累計有效觀看秒數、完成測驗及取得展示版研習證明。展示影片不代表正式教材。", DurationSeconds=15, RequiredSeconds=10, PassingScore=60, VideoUrl="/media/sample_training.mp4" };
        var course2 = new Course { Name="多元文化與族群教育", Category="多元文化教育",Description="正式版課程示意；等待管理員上傳影片教材後開放完整學習。", DurationSeconds=2700,RequiredSeconds=2400,PassingScore=60 };
        var course3 = new Course { Name="文化回應式教學設計", Category="教學實務",Description="正式版課程示意；涵蓋教材、線上測驗及學習成效。",DurationSeconds=3600,RequiredSeconds=3300,PassingScore=60 };
        db.Courses.AddRange(sample,course2,course3);
        await db.SaveChangesAsync();
        db.ExamQuestions.AddRange(
            new ExamQuestion { CourseId=sample.Id, Order=1, Prompt="觀看研習影片時，直接快轉到結尾可以算成完整觀看時數嗎？",OptionsJson=JsonSerializer.Serialize(new[]{"可以","不可以","由學員自行決定"}),CorrectIndex=1 },
            new ExamQuestion { CourseId=sample.Id, Order=2, Prompt="研習平台應將哪些資料分別保存？",OptionsJson=JsonSerializer.Serialize(new[]{"僅影片檔案","僅測驗分數","學習時數與測驗成績"}),CorrectIndex=2 });
        await db.SaveChangesAsync();
    }
}
