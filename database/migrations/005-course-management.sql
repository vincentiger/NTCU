BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [VideoMaterials] ADD [ExternalUrl] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [PlaybackGrants] ADD [IsLearner] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [ExamQuestions] ADD [Deleted] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [ExamQuestions] ADD [Enabled] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [ExamQuestions] ADD [Explanation] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [ExamQuestions] ADD [Score] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [ExamQuestions] ADD [Type] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [ExamQuestions] ADD [Version] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Enrollments] ADD [AdjustedSeconds] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Enrollments] ADD [AwardedHours] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Enrollments] ADD [PassedUtc] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Enrollments] ADD [Revision] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Enrollments] ADD [RuleId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [CourseVideos] ADD [AvailableFrom] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [CourseVideos] ADD [AvailableUntil] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [CourseVideos] ADD [ChapterId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [CourseVideos] ADD [Published] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [CourseVideos] ADD [Subtitle] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [Archived] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [DrawCount] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [ExamMinutes] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [Revision] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [ShuffleOptions] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [ShuffleQuestions] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [UnpublishDate] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [UpdatedUtc] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Courses] ADD [VideoDescription] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE TABLE [CourseChapters] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Order] int NOT NULL,
        [Enabled] bit NOT NULL,
        CONSTRAINT [PK_CourseChapters] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseChapters_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE TABLE [CourseRules] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Version] int NOT NULL,
        [WatchSeconds] int NOT NULL,
        [ScoreMin] int NOT NULL,
        [ScorePolicy] nvarchar(max) NOT NULL,
        [RetakeLimit] int NOT NULL,
        [PassMode] nvarchar(max) NOT NULL,
        [Sequential] bit NOT NULL,
        [RequireSurvey] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_CourseRules] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseRules_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE TABLE [ExamPapers] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] int NOT NULL,
        [MemberId] int NOT NULL,
        [QuestionsJson] nvarchar(max) NOT NULL,
        [StartedUtc] datetime2 NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [SubmittedUtc] datetime2 NULL,
        [Score] int NULL,
        [Revision] int NOT NULL,
        CONSTRAINT [PK_ExamPapers] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE TABLE [VideoWatches] (
        [Id] int NOT NULL IDENTITY,
        [EnrollmentId] int NOT NULL,
        [VideoId] int NOT NULL,
        [Seconds] int NOT NULL,
        [RangesJson] nvarchar(max) NOT NULL,
        [SessionId] uniqueidentifier NOT NULL,
        [LastPosition] float NOT NULL,
        [LastPingUtc] datetime2 NOT NULL,
        [HasBaseline] bit NOT NULL,
        [Revision] int NOT NULL,
        CONSTRAINT [PK_VideoWatches] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VideoWatches_Enrollments_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [Enrollments] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE INDEX [IX_Enrollments_RuleId] ON [Enrollments] ([RuleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE INDEX [IX_CourseVideos_ChapterId] ON [CourseVideos] ([ChapterId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE INDEX [IX_CourseChapters_CourseId] ON [CourseChapters] ([CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseRules_CourseId_Version] ON [CourseRules] ([CourseId], [Version]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE INDEX [IX_ExamPapers_MemberId_CourseId] ON [ExamPapers] ([MemberId], [CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    CREATE UNIQUE INDEX [IX_VideoWatches_EnrollmentId_VideoId] ON [VideoWatches] ([EnrollmentId], [VideoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [CourseVideos] ADD CONSTRAINT [FK_CourseVideos_CourseChapters_ChapterId] FOREIGN KEY ([ChapterId]) REFERENCES [CourseChapters] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    ALTER TABLE [Enrollments] ADD CONSTRAINT [FK_Enrollments_CourseRules_RuleId] FOREIGN KEY ([RuleId]) REFERENCES [CourseRules] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN

    UPDATE Courses SET Revision=1, UpdatedUtc=GETUTCDATE(), DrawCount=5, ExamMinutes=60, ShuffleOptions=1, ShuffleQuestions=1;
    UPDATE Enrollments SET Revision=1;
    UPDATE e SET PassedUtc=GETUTCDATE(),AwardedHours=c.Hours FROM Enrollments e JOIN Courses c ON c.Id=e.CourseId WHERE e.WatchedSeconds>=c.RequiredSeconds AND e.BestScore>=c.PassingScore;
    UPDATE ExamQuestions SET Enabled=1, Score=20, Version=1, Type=CASE WHEN (SELECT COUNT(*) FROM OPENJSON(OptionsJson))=2 THEN 'tf' ELSE 'single' END;
    UPDATE CourseVideos SET Published=1;
    INSERT INTO CourseChapters(CourseId,Title,Description,[Order],Enabled)
    SELECT DISTINCT CourseId,N'課程影片',N'由既有課程影片關聯保留',0,1 FROM CourseVideos;
    UPDATE v SET ChapterId=c.Id FROM CourseVideos v JOIN CourseChapters c ON c.CourseId=v.CourseId;
    UPDATE c SET DrawCount=CASE WHEN q.n>50 THEN 50 ELSE q.n END FROM Courses c JOIN (SELECT CourseId,COUNT(*) n FROM ExamQuestions GROUP BY CourseId) q ON c.Id=q.CourseId;

END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125010418_CourseManagementB02B07'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125010418_CourseManagementB02B07', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125011110_WatchCreditBudget'
)
BEGIN
    ALTER TABLE [VideoWatches] ADD [CreditRemainder] float NOT NULL DEFAULT 0.0E0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125011110_WatchCreditBudget'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125011110_WatchCreditBudget', N'8.0.11');
END;
GO

COMMIT;
GO

