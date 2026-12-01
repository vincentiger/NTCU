-- Laptop-only demonstration data. Idempotent; never alters existing courses.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
BEGIN TRANSACTION;
DECLARE @video int, @owner int, @duration int;
SELECT TOP(1) @video=v.Id,@owner=v.OwnerId,@duration=v.DurationSeconds
FROM VideoMaterials v JOIN MediaJobs m ON m.Id=v.ActiveMediaId
WHERE m.State='Ready' ORDER BY v.Id DESC;
IF @video IS NULL THROW 50001, 'No ready video available.', 1;
DECLARE @i int=1;
WHILE @i<=3
BEGIN
 DECLARE @code nvarchar(40)=CONCAT('DEMO_REMINDER_20261130_0',@i);
 IF NOT EXISTS(SELECT 1 FROM Courses WHERE Code=@code)
 BEGIN
  INSERT Courses(OwnerId,Name,Code,Category,Description,DurationSeconds,RequiredSeconds,PassingScore,Published,Tag,Types,Hours,PublishDate,UpdatedUtc,Revision,StartsAt,EndsAt)
  VALUES(@owner,CONCAT(N'提醒測試 0',@i,N'｜原住民族教育研習'),@code,N'展示測試',N'提醒功能測試課程，共用現有影片；非正式研習課程。',@duration,@duration,60,1,CASE WHEN @i IN(2,4) THEN N'推薦' ELSE N'' END,4,CAST(@duration AS decimal(10,4))/3600,DATEADD(day,-(4-@i),SYSUTCDATETIME()),SYSUTCDATETIME(),1,DATEADD(hour,9,CAST(CAST(DATEADD(day,@i+1,DATEADD(hour,8,SYSUTCDATETIME())) AS date) AS datetime2)),DATEADD(day,14,DATEADD(hour,8,SYSUTCDATETIME())));
  DECLARE @course int=SCOPE_IDENTITY();
  INSERT CourseChapters(CourseId,Title,Description,[Order],Enabled) VALUES(@course,N'展示章節',N'首頁驗證共用影片',1,1);
  DECLARE @chapter int=SCOPE_IDENTITY();
  INSERT CourseVideos(CourseId,VideoId,[Order],AccessKey,ChapterId,Published,Subtitle,AllChapters)
  VALUES(@course,@video,1,NEWID(),@chapter,1,N'',1);
  INSERT CourseRules(CourseId,Version,WatchSeconds,ScoreMin,ScorePolicy,RetakeLimit,PassMode,Sequential,RequireSurvey,CreatedUtc,Reason)
  VALUES(@course,1,@duration,60,'highest',0,'watch_only',0,0,SYSUTCDATETIME(),N'使用者授權建立首頁展示測試課程');
 END;
 SET @i+=1;
END;
DECLARE @member int=(SELECT Id FROM Members WHERE Email='vincent@volx.com');
IF @member IS NULL THROW 50002,'Requested test member not found.',1;
INSERT Enrollments(MemberId,CourseId,EnrolledUtc,WatchedRangesJson,WatchedSeconds,BestScore,Revision,RuleId)
SELECT @member,c.Id,SYSUTCDATETIME(),N'[]',0,-1,c.Revision,r.Id FROM Courses c CROSS APPLY(SELECT TOP(1) Id FROM CourseRules WHERE CourseId=c.Id ORDER BY Version DESC) r
WHERE c.Code LIKE 'DEMO_REMINDER_20261130_%' AND NOT EXISTS(SELECT 1 FROM Enrollments e WHERE e.MemberId=@member AND e.CourseId=c.Id);
COMMIT;
SELECT Id,Code,Name,Tag,Published,PublishDate FROM Courses WHERE Code LIKE 'DEMO_REMINDER_20261130_%' ORDER BY PublishDate DESC;
