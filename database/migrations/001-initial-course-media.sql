IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [Announcements] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [PublishedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Announcements] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [Courses] (
        [Id] int NOT NULL IDENTITY,
        [OwnerId] int NULL,
        [ActiveMediaId] uniqueidentifier NULL,
        [Name] nvarchar(max) NOT NULL,
        [Category] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [DurationSeconds] int NOT NULL,
        [RequiredSeconds] int NOT NULL,
        [PassingScore] int NOT NULL,
        [VideoUrl] nvarchar(max) NULL,
        [Published] bit NOT NULL,
        CONSTRAINT [PK_Courses] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [Enrollments] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [CourseId] int NOT NULL,
        [EnrolledUtc] datetime2 NOT NULL,
        [WatchedRangesJson] nvarchar(max) NOT NULL,
        [WatchedSeconds] int NOT NULL,
        [BestScore] int NOT NULL,
        CONSTRAINT [PK_Enrollments] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [ExamAttempts] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [CourseId] int NOT NULL,
        [Score] int NOT NULL,
        [SubmittedUtc] datetime2 NOT NULL,
        [AnswersJson] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ExamAttempts] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [ExamQuestions] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Order] int NOT NULL,
        [Prompt] nvarchar(max) NOT NULL,
        [OptionsJson] nvarchar(max) NOT NULL,
        [CorrectIndex] int NOT NULL,
        CONSTRAINT [PK_ExamQuestions] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [Faqs] (
        [Id] int NOT NULL IDENTITY,
        [Question] nvarchar(max) NOT NULL,
        [Answer] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Faqs] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [MemberAudits] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [Field] nvarchar(max) NOT NULL,
        [Before] nvarchar(max) NOT NULL,
        [After] nvarchar(max) NOT NULL,
        [ChangedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_MemberAudits] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [Members] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Email] nvarchar(450) NOT NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [CitizenIdEncrypted] nvarchar(max) NOT NULL,
        [County] nvarchar(max) NOT NULL,
        [Organization] nvarchar(max) NOT NULL,
        [TeacherCategory] nvarchar(max) NOT NULL,
        [RegisteredUtc] datetime2 NOT NULL,
        [EmailVerified] bit NOT NULL,
        CONSTRAINT [PK_Members] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [PipelineAudits] (
        [Id] bigint NOT NULL IDENTITY,
        [CreatedUtc] datetime2 NOT NULL,
        [ActorId] int NULL,
        [Action] nvarchar(max) NOT NULL,
        [CourseId] int NULL,
        [Target] nvarchar(max) NOT NULL,
        [Before] nvarchar(max) NOT NULL,
        [After] nvarchar(max) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [Result] nvarchar(max) NOT NULL,
        [SourceIp] nvarchar(max) NOT NULL,
        [CorrelationId] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_PipelineAudits] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [SurveyResponses] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [CourseId] int NOT NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(max) NOT NULL,
        [SubmittedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SurveyResponses] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [WatchSessions] (
        [Id] uniqueidentifier NOT NULL,
        [MemberId] int NOT NULL,
        [CourseId] int NOT NULL,
        [LastPingUtc] datetime2 NOT NULL,
        [LastPosition] float NOT NULL,
        [HasBaseline] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_WatchSessions] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [MediaJobs] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] int NOT NULL,
        [UploadedBy] int NOT NULL,
        [OriginalName] nvarchar(max) NOT NULL,
        [Sha256] nvarchar(max) NOT NULL,
        [Size] bigint NOT NULL,
        [State] nvarchar(32) NOT NULL,
        [Attempts] int NOT NULL,
        [Failures] int NOT NULL,
        [LeaseToken] nvarchar(32) NULL,
        [LeaseUntilUtc] datetime2 NULL,
        [NextAttemptUtc] datetime2 NOT NULL,
        [OutputVersion] nvarchar(max) NULL,
        [Error] nvarchar(max) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_MediaJobs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MediaJobs_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE TABLE [PlaybackGrants] (
        [TokenHash] nvarchar(64) NOT NULL,
        [MediaId] uniqueidentifier NOT NULL,
        [UserId] int NOT NULL,
        [SessionId] nvarchar(64) NOT NULL,
        [OutputVersion] nvarchar(max) NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [Revoked] bit NOT NULL,
        CONSTRAINT [PK_PlaybackGrants] PRIMARY KEY ([TokenHash]),
        CONSTRAINT [FK_PlaybackGrants_MediaJobs_MediaId] FOREIGN KEY ([MediaId]) REFERENCES [MediaJobs] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Enrollments_MemberId_CourseId] ON [Enrollments] ([MemberId], [CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExamQuestions_CourseId_Order] ON [ExamQuestions] ([CourseId], [Order]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE INDEX [IX_MediaJobs_CourseId] ON [MediaJobs] ([CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE INDEX [IX_MediaJobs_State_NextAttemptUtc] ON [MediaJobs] ([State], [NextAttemptUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Members_Email] ON [Members] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE INDEX [IX_PipelineAudits_CreatedUtc] ON [PipelineAudits] ([CreatedUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE INDEX [IX_PlaybackGrants_MediaId] ON [PlaybackGrants] ([MediaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE INDEX [IX_PlaybackGrants_UserId_SessionId] ON [PlaybackGrants] ([UserId], [SessionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SurveyResponses_MemberId_CourseId] ON [SurveyResponses] ([MemberId], [CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124031625_InitialCourseMedia'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261124031625_InitialCourseMedia', N'8.0.11');
END;
GO

COMMIT;
GO

