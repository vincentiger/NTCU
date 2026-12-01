-- 學員管理展示資料（僅限本機 .\MSSQLSERVER01 / NTCU_LMS_DevMedia_20261124）。可重複執行；只處理 survey-demo-NN@demo.invalid 展示學員。
-- 內容：展示學員在課程 27/28/29 的選課、觀看進度、測驗紀錄與通過狀態。不修改既有真實帳號、課程與規則。
-- 移除方式見檔尾註解。
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
IF DB_NAME()<>N'NTCU_LMS_DevMedia_20261124' THROW 50001, 'Only for the local demo database.', 1;
BEGIN TRANSACTION;

-- n = 展示學員編號；Course；Watch = 觀看比例(%)；Score = 最佳成績(-1 未應試)；Tries = 測驗次數；Days = 幾天前選課
DECLARE @plan TABLE(n int, CourseId int, Watch int, Score int, Tries int, Days int);
INSERT @plan VALUES
 (1,27,100,100,1,25),(1,29,100,80,2,20),(1,28,60,-1,0,6),
 (2,27,100,80,1,24),(2,28,100,100,1,18),
 (3,29,100,100,1,22),(3,27,45,-1,0,9),
 (4,27,100,40,2,21),(4,29,100,60,3,15),
 (5,28,100,80,1,19),(5,29,30,-1,0,5),
 (6,27,100,100,1,23),(6,28,100,60,2,17),(6,29,100,80,1,12),
 (7,29,0,-1,0,2),
 (8,27,80,-1,0,11),(8,28,100,40,1,8),
 (9,29,100,100,1,16),
 (10,27,100,60,1,14),(10,29,10,-1,0,3),
 (11,28,100,80,1,13),
 (12,27,100,20,1,10),(12,28,25,-1,0,4),
 (13,29,100,80,2,12),(13,27,100,100,1,7),
 (14,28,0,-1,0,1);
-- 學員 15 刻意不選課，展示「尚未選修任何課程」。

DECLARE @rows TABLE(MemberId int, CourseId int, Watched int, Score int, Tries int, Enrolled datetime2, Passed datetime2 NULL, Hours decimal(18,2));
INSERT @rows
SELECT m.Id,p.CourseId,
       c.RequiredSeconds*p.Watch/100,
       p.Score,p.Tries,
       DATEADD(day,-p.Days,SYSUTCDATETIME()),
       CASE WHEN p.Watch>=100 AND p.Score>=c.PassingScore THEN DATEADD(day,-p.Days+3,SYSUTCDATETIME()) END,
       CASE WHEN p.Watch>=100 AND p.Score>=c.PassingScore THEN c.Hours ELSE 0 END
FROM @plan p
JOIN Members m ON m.Email=CONCAT('survey-demo-',RIGHT(CONCAT('0',p.n),2),'@demo.invalid')
JOIN Courses c ON c.Id=p.CourseId;

IF (SELECT COUNT(*) FROM @rows)<>(SELECT COUNT(*) FROM @plan) THROW 50002, 'Demo learners or courses missing; run seed-survey-demo.sql first.', 1;

-- 1) 選課與進度（已存在則更新為展示值）
MERGE Enrollments AS t
USING @rows AS s ON t.MemberId=s.MemberId AND t.CourseId=s.CourseId
WHEN MATCHED THEN UPDATE SET WatchedSeconds=s.Watched,BestScore=s.Score,PassedUtc=s.Passed,AwardedHours=s.Hours,EnrolledUtc=s.Enrolled,WatchedRangesJson=CASE WHEN s.Watched>0 THEN CONCAT('[[0,',s.Watched,']]') ELSE '[]' END
WHEN NOT MATCHED THEN INSERT(MemberId,CourseId,EnrolledUtc,WatchedRangesJson,WatchedSeconds,BestScore,AdjustedSeconds,AwardedHours,PassedUtc,Revision)
 VALUES(s.MemberId,s.CourseId,s.Enrolled,CASE WHEN s.Watched>0 THEN CONCAT('[[0,',s.Watched,']]') ELSE '[]' END,s.Watched,s.Score,0,s.Hours,s.Passed,1);

-- 2) 測驗紀錄：重建展示學員的作答紀錄；最後一次為最佳成績，之前的次數成績較低
DELETE a FROM ExamAttempts a JOIN Members m ON m.Id=a.MemberId WHERE m.Email LIKE 'survey-demo-%@demo.invalid';
;WITH k AS (SELECT 1 AS i UNION ALL SELECT 2 UNION ALL SELECT 3)
INSERT ExamAttempts(MemberId,CourseId,Score,SubmittedUtc,AnswersJson)
SELECT r.MemberId,r.CourseId,
       CASE WHEN k.i=r.Tries THEN r.Score ELSE CASE WHEN r.Score-20*(r.Tries-k.i)<0 THEN 0 ELSE r.Score-20*(r.Tries-k.i) END END,
       DATEADD(hour,k.i*5,DATEADD(day,2,r.Enrolled)),N'[]'
FROM @rows r JOIN k ON k.i<=r.Tries
WHERE r.Score>=0;

COMMIT;

SELECT m.Name,c.Code,e.WatchedSeconds,c.RequiredSeconds,e.BestScore,e.AwardedHours,CASE WHEN e.PassedUtc IS NULL THEN N'' ELSE N'通過' END Passed
FROM Enrollments e JOIN Members m ON m.Id=e.MemberId JOIN Courses c ON c.Id=e.CourseId
WHERE m.Email LIKE 'survey-demo-%@demo.invalid' ORDER BY m.Id,c.Id;

/* 移除方式（僅本機）：
DELETE a FROM ExamAttempts a JOIN Members m ON m.Id=a.MemberId WHERE m.Email LIKE 'survey-demo-%@demo.invalid';
DELETE e FROM Enrollments e JOIN Members m ON m.Id=e.MemberId WHERE m.Email LIKE 'survey-demo-%@demo.invalid';
*/
