-- 滿意度問卷展示資料（僅限本機 .\MSSQLSERVER01 / NTCU_LMS_DevMedia_20261124）。可重複執行；不修改既有會員、課程與填答。
-- 內容：15 位展示學員（survey-demo-NN@demo.invalid，無法登入）、課程 28/29 專用題目第 1 版、課程 27/28/29 的問卷填答。
-- 移除方式見檔尾註解。
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
IF DB_NAME()<>N'NTCU_LMS_DevMedia_20261124' THROW 50001, 'Only for the local demo database.', 1;
BEGIN TRANSACTION;

DECLARE @shared int=(SELECT TOP(1) Id FROM SurveyQuestionSets WHERE CourseId IS NULL ORDER BY Version DESC);
IF @shared IS NULL THROW 50002, 'Shared question set missing; open the admin survey page once first.', 1;

-- 1) 展示學員
DECLARE @names TABLE(n int PRIMARY KEY, Name nvarchar(40), Org nvarchar(80), County nvarchar(20));
INSERT @names VALUES
 (1,N'展示學員 王怡君',N'臺中市立大德國小',N'臺中市'),(2,N'展示學員 林志明',N'南投縣仁愛國中',N'南投縣'),
 (3,N'展示學員 陳美玲',N'花蓮縣秀林國小',N'花蓮縣'),(4,N'展示學員 張家豪',N'臺東縣太麻里國小',N'臺東縣'),
 (5,N'展示學員 李佩珊',N'屏東縣來義高中',N'屏東縣'),(6,N'展示學員 黃柏翰',N'新竹縣尖石國中',N'新竹縣'),
 (7,N'展示學員 吳雅婷',N'高雄市那瑪夏國中',N'高雄市'),(8,N'展示學員 劉建宏',N'宜蘭縣南澳國小',N'宜蘭縣'),
 (9,N'展示學員 蔡宜蓁',N'苗栗縣泰安國中',N'苗栗縣'),(10,N'展示學員 楊承恩',N'桃園市復興國小',N'桃園市'),
 (11,N'展示學員 許淑芬',N'嘉義縣阿里山國中小',N'嘉義縣'),(12,N'展示學員 鄭宇翔',N'臺北市立南港高中',N'臺北市'),
 (13,N'展示學員 謝欣怡',N'新北市烏來國中小',N'新北市'),(14,N'展示學員 洪子軒',N'臺中市和平國小',N'臺中市'),
 (15,N'展示學員 曾雅雯',N'花蓮縣光復國中',N'花蓮縣');
INSERT Members(Name,Email,PasswordHash,CitizenIdEncrypted,County,Organization,TeacherCategory,RegisteredUtc,EmailVerified)
SELECT Name,CONCAT('survey-demo-',RIGHT(CONCAT('0',n),2),'@demo.invalid'),N'DEMO-NO-LOGIN',N'',County,Org,N'展示資料',DATEADD(day,-30,SYSUTCDATETIME()),0
FROM @names x WHERE NOT EXISTS(SELECT 1 FROM Members m WHERE m.Email=CONCAT('survey-demo-',RIGHT(CONCAT('0',x.n),2),'@demo.invalid'));

-- 2) 課程專用題目（僅在該課程尚無題組時建立）
IF NOT EXISTS(SELECT 1 FROM SurveyQuestionSets WHERE CourseId=29)
 INSERT SurveyQuestionSets(CourseId,Version,QuestionsJson,CreatedUtc,CreatedBy) VALUES(29,1,
 N'[{"key":"c1","type":"scale","title":"本課程的歷史探究教案範例，有助於我設計自己的課程。","options":[]},{"key":"c2","type":"single","title":"您預計多久內將本課程內容應用於教學？","options":["一個月內","一學期內","一學年內","暫無規劃"]}]',SYSUTCDATETIME(),NULL);
IF NOT EXISTS(SELECT 1 FROM SurveyQuestionSets WHERE CourseId=28)
 INSERT SurveyQuestionSets(CourseId,Version,QuestionsJson,CreatedUtc,CreatedBy) VALUES(28,1,
 N'[{"key":"c1","type":"single","title":"您目前的族語教學經驗？","options":["未曾教授","1～3 年","3 年以上"]}]',SYSUTCDATETIME(),NULL);

-- 3) 填答：課程 29 有 12 份、28 有 8 份、27 有 5 份
DECLARE @plan TABLE(CourseId int, Cnt int);
INSERT @plan VALUES(29,12),(28,8),(27,5);
DECLARE @comments TABLE(n int PRIMARY KEY, T nvarchar(200));
INSERT @comments VALUES(0,N''),(1,N'教案範例很實用，希望能提供可下載的學習單。'),(2,N''),(3,N'影片節奏適中，若能加上字幕會更好。'),
 (4,N'希望增加部落耆老訪談的實例。'),(5,N''),(6,N'課程內容豐富，建議分段提供小測驗。'),(7,N'平台操作順暢，手機觀看也沒問題。');
DECLARE @c int,@cnt int,@i int,@member int,@seed int,@courseSet int,@courseJson nvarchar(400),@rating int,@json nvarchar(max),@comment nvarchar(200);
DECLARE @s TABLE(k int, v int);
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT CourseId,Cnt FROM @plan;
OPEN cur;FETCH NEXT FROM cur INTO @c,@cnt;
WHILE @@FETCH_STATUS=0
BEGIN
 SET @courseSet=(SELECT TOP(1) Id FROM SurveyQuestionSets WHERE CourseId=@c ORDER BY Version DESC);
 SET @i=1;
 WHILE @i<=@cnt
 BEGIN
  SET @member=(SELECT Id FROM Members WHERE Email=CONCAT('survey-demo-',RIGHT(CONCAT('0',@i),2),'@demo.invalid'));
  IF @member IS NOT NULL AND NOT EXISTS(SELECT 1 FROM SurveyResponses WHERE MemberId=@member AND CourseId=@c)
  BEGIN
   SET @seed=@c*97+@i*13;
   -- 分數偏向 4～5 分（展示用的擬真分布）
   DELETE @s;
   INSERT @s SELECT k,CHOOSE(ABS(CHECKSUM(@seed*7+k*31))%10+1,5,5,5,4,4,4,4,3,3,2) FROM (VALUES(1),(2),(3),(4),(5),(6),(7)) t(k);
   SET @rating=(SELECT v FROM @s WHERE k=6);
   SET @courseJson=CASE
    WHEN @c=29 AND @courseSet IS NOT NULL THEN CONCAT(',"course":{"setId":',@courseSet,',"answers":{"c1":',(SELECT v FROM @s WHERE k=7),',"c2":',ABS(CHECKSUM(@seed*3))%4,'}}')
    WHEN @c=28 AND @courseSet IS NOT NULL THEN CONCAT(',"course":{"setId":',@courseSet,',"answers":{"c1":',ABS(CHECKSUM(@seed*5))%3,'}}')
    ELSE N',"course":null' END;
   SET @comment=(SELECT T FROM @comments WHERE n=ABS(CHECKSUM(@seed*11))%8);
   SET @json=CONCAT(N'{"shared":{"setId":',@shared,N',"answers":{"q1":',(SELECT v FROM @s WHERE k=1),N',"q2":',(SELECT v FROM @s WHERE k=2),N',"q3":',(SELECT v FROM @s WHERE k=3),N',"q4":',(SELECT v FROM @s WHERE k=4),N',"q5":',(SELECT v FROM @s WHERE k=5),N'}}',@courseJson,N',"comment":"',@comment,N'"}');
   INSERT SurveyResponses(MemberId,CourseId,Rating,Comment,SubmittedUtc,AnswersJson,FormVersion)
   VALUES(@member,@c,@rating,@comment,DATEADD(hour,-(@i*41+@c*3),SYSUTCDATETIME()),@json,3);
  END;
  SET @i+=1;
 END;
 FETCH NEXT FROM cur INTO @c,@cnt;
END;
CLOSE cur;DEALLOCATE cur;
COMMIT;

SELECT r.CourseId,c.Code,COUNT(*) Responses,CAST(AVG(CAST(r.Rating AS decimal(4,2))) AS decimal(4,2)) AvgRating
FROM SurveyResponses r JOIN Courses c ON c.Id=r.CourseId JOIN Members m ON m.Id=r.MemberId
WHERE m.Email LIKE 'survey-demo-%@demo.invalid' GROUP BY r.CourseId,c.Code ORDER BY r.CourseId;

/* 移除展示資料（需要時手動執行）：
DELETE r FROM SurveyResponses r JOIN Members m ON m.Id=r.MemberId WHERE m.Email LIKE 'survey-demo-%@demo.invalid';
DELETE FROM Members WHERE Email LIKE 'survey-demo-%@demo.invalid';  -- 若有其他資料表參照會失敗，屆時再逐表確認
-- 課程專用題組 (CourseId 28/29, Version 1) 若已被正式填答引用則不要刪除。
*/
