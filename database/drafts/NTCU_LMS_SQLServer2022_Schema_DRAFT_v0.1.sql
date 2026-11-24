/*
NTCU LMS — SQL Server 2022 DRAFT v0.1 / 2026-11-24
DESIGN ONLY. DO NOT EXECUTE on existing databases, TEST, or production.
Prerequisite: create a NEW EMPTY DATABASE and review D-TECH/PII/EXAM/DELETE/EXPORT.
All times UTC (datetime2(3)). No ON DELETE CASCADE. No seeded real personal data.
M10 Surveys and LEARN-02/03 deliberately excluded from executable DDL.
Execution in SSMS/sqlcmd only after review; GO separates batches.
*/
SET NOCOUNT ON;
GO
CREATE SCHEMA identity_core;
GO
CREATE SCHEMA catalog;
GO
CREATE SCHEMA study;
GO
CREATE SCHEMA assessment;
GO
CREATE SCHEMA certification;
GO
CREATE SCHEMA content_core;
GO
CREATE SCHEMA operations;
GO
CREATE SCHEMA governance;
GO

-- 01 Identity and RBAC
CREATE TABLE identity_core.Users (
 UserId bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
 Email nvarchar(320) NOT NULL,
 PasswordHash nvarchar(512) NOT NULL,
 AccountStatus varchar(20) NOT NULL CONSTRAINT DF_Users_Status DEFAULT ('PENDING'),
 EmailVerifiedAt datetime2(3) NULL,
 CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Users_Created DEFAULT SYSUTCDATETIME(),
 UpdatedAt datetime2(3) NOT NULL CONSTRAINT DF_Users_Updated DEFAULT SYSUTCDATETIME(),
 DeactivatedAt datetime2(3) NULL,
 RowVer rowversion NOT NULL,
 CONSTRAINT CK_Users_Status CHECK (AccountStatus IN ('PENDING','ACTIVE','DISABLED','DELETED'))
);
GO
-- Normalization/collation and re-registration behavior pending D-DELETE-01; active-only uniqueness is intentional draft.
CREATE UNIQUE INDEX UX_Users_Email_Active ON identity_core.Users(Email) WHERE AccountStatus <> 'DELETED';
GO
CREATE TABLE identity_core.UserProfiles (
 UserId bigint NOT NULL CONSTRAINT PK_UserProfiles PRIMARY KEY,
 DisplayName nvarchar(120) NOT NULL,
 CountyName nvarchar(80) NULL,
 OrganizationName nvarchar(240) NULL,
 TeacherCategory nvarchar(100) NULL,
 -- D-PII-01: ID number purposely not included. Never store plaintext without written decision.
 UpdatedAt datetime2(3) NOT NULL CONSTRAINT DF_UserProfiles_Updated DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_UserProfiles_Users FOREIGN KEY(UserId) REFERENCES identity_core.Users(UserId)
);
GO
CREATE TABLE identity_core.AuthTokens (
 TokenId bigint IDENTITY(1,1) CONSTRAINT PK_AuthTokens PRIMARY KEY,
 UserId bigint NOT NULL,
 TokenType varchar(24) NOT NULL,
 TokenHash varbinary(32) NOT NULL,
 ExpiresAt datetime2(3) NOT NULL,
 ConsumedAt datetime2(3) NULL,
 CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_AuthTokens_Created DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_AuthTokens_Users FOREIGN KEY(UserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_AuthTokens_Type CHECK (TokenType IN ('VERIFY_EMAIL','RESET_PASSWORD')),
 CONSTRAINT UQ_AuthTokens_Hash UNIQUE(TokenHash)
);
GO
CREATE INDEX IX_AuthTokens_User_Type ON identity_core.AuthTokens(UserId,TokenType,ExpiresAt);
GO
CREATE TABLE identity_core.Roles (
 RoleId int IDENTITY(1,1) CONSTRAINT PK_Roles PRIMARY KEY,
 RoleCode varchar(50) NOT NULL CONSTRAINT UQ_Roles_Code UNIQUE,
 RoleName nvarchar(100) NOT NULL,
 IsEnabled bit NOT NULL DEFAULT 1
);
GO
CREATE TABLE identity_core.Permissions (
 PermissionId int IDENTITY(1,1) CONSTRAINT PK_Permissions PRIMARY KEY,
 PermissionCode varchar(100) NOT NULL CONSTRAINT UQ_Permissions_Code UNIQUE,
 Description nvarchar(300) NULL
);
GO
CREATE TABLE identity_core.RolePermissions (
 RoleId int NOT NULL,
 PermissionId int NOT NULL,
 CONSTRAINT PK_RolePermissions PRIMARY KEY(RoleId,PermissionId),
 CONSTRAINT FK_RolePermissions_Roles FOREIGN KEY(RoleId) REFERENCES identity_core.Roles(RoleId),
 CONSTRAINT FK_RolePermissions_Permissions FOREIGN KEY(PermissionId) REFERENCES identity_core.Permissions(PermissionId)
);
GO
CREATE TABLE identity_core.UserRoles (
 UserId bigint NOT NULL,
 RoleId int NOT NULL,
 AssignedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT PK_UserRoles PRIMARY KEY(UserId,RoleId),
 CONSTRAINT FK_UserRoles_Users FOREIGN KEY(UserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT FK_UserRoles_Roles FOREIGN KEY(RoleId) REFERENCES identity_core.Roles(RoleId)
);
GO

-- 02 Courses / immutable-ish versions / media references (binary objects NOT stored in SQL)
CREATE TABLE catalog.Courses (
 CourseId bigint IDENTITY(1,1) CONSTRAINT PK_Courses PRIMARY KEY,
 CourseCode varchar(60) NOT NULL CONSTRAINT UQ_Courses_Code UNIQUE,
 Title nvarchar(300) NOT NULL,
 Description nvarchar(max) NULL,
 CourseStatus varchar(20) NOT NULL DEFAULT 'DRAFT',
 EnrollmentOpenAt datetime2(3) NULL,
 EnrollmentCloseAt datetime2(3) NULL,
 Capacity int NULL,
 CreatedBy bigint NOT NULL,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 UpdatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 RowVer rowversion NOT NULL,
 CONSTRAINT FK_Courses_Creator FOREIGN KEY(CreatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_Courses_Status CHECK (CourseStatus IN ('DRAFT','REVIEW','PUBLISHED','ARCHIVED')),
 CONSTRAINT CK_Courses_Capacity CHECK (Capacity IS NULL OR Capacity >= 0),
 CONSTRAINT CK_Courses_EnrollmentWindow CHECK (EnrollmentOpenAt IS NULL OR EnrollmentCloseAt IS NULL OR EnrollmentOpenAt <= EnrollmentCloseAt)
);
GO
CREATE TABLE catalog.CourseVersions (
 CourseVersionId bigint IDENTITY(1,1) CONSTRAINT PK_CourseVersions PRIMARY KEY,
 CourseId bigint NOT NULL,
 VersionNo int NOT NULL,
 TitleSnapshot nvarchar(300) NOT NULL,
 DescriptionSnapshot nvarchar(max) NULL,
 PublishedAt datetime2(3) NULL,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_CourseVersions_Courses FOREIGN KEY(CourseId) REFERENCES catalog.Courses(CourseId),
 CONSTRAINT UQ_CourseVersions_No UNIQUE(CourseId,VersionNo),
 CONSTRAINT CK_CourseVersions_No CHECK (VersionNo > 0)
);
GO
CREATE TABLE catalog.CourseSections (
 SectionId bigint IDENTITY(1,1) CONSTRAINT PK_CourseSections PRIMARY KEY,
 CourseVersionId bigint NOT NULL,
 SectionOrder int NOT NULL,
 Title nvarchar(300) NOT NULL,
 Description nvarchar(max) NULL,
 RequiredFlag bit NOT NULL DEFAULT 1,
 CONSTRAINT FK_CourseSections_Version FOREIGN KEY(CourseVersionId) REFERENCES catalog.CourseVersions(CourseVersionId),
 CONSTRAINT UQ_CourseSections_Order UNIQUE(CourseVersionId,SectionOrder),
 CONSTRAINT CK_CourseSections_Order CHECK (SectionOrder > 0)
);
GO
CREATE TABLE catalog.MediaAssets (
 MediaId bigint IDENTITY(1,1) CONSTRAINT PK_MediaAssets PRIMARY KEY,
 AssetKey uniqueidentifier NOT NULL DEFAULT NEWID() CONSTRAINT UQ_MediaAssets_AssetKey UNIQUE,
 Title nvarchar(300) NOT NULL,
 Description nvarchar(max) NULL,
 StorageKey nvarchar(600) NOT NULL,
 MediaStatus varchar(20) NOT NULL DEFAULT 'UPLOADED',
 DurationSeconds int NULL,
 Sha256 varbinary(32) NULL,
 CreatedBy bigint NOT NULL,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_MediaAssets_Creator FOREIGN KEY(CreatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_MediaAssets_Status CHECK (MediaStatus IN ('UPLOADED','QUEUED','PROCESSING','READY','FAILED','ARCHIVED')),
 CONSTRAINT CK_MediaAssets_Duration CHECK (DurationSeconds IS NULL OR DurationSeconds > 0)
);
GO
CREATE TABLE catalog.MediaVariants (
 MediaVariantId bigint IDENTITY(1,1) CONSTRAINT PK_MediaVariants PRIMARY KEY,
 MediaId bigint NOT NULL,
 VariantCode varchar(50) NOT NULL,
 PlaylistStorageKey nvarchar(600) NOT NULL,
 BitrateKbps int NULL,
 WidthPx int NULL,
 HeightPx int NULL,
 CONSTRAINT FK_MediaVariants_Media FOREIGN KEY(MediaId) REFERENCES catalog.MediaAssets(MediaId),
 CONSTRAINT UQ_MediaVariants_Code UNIQUE(MediaId,VariantCode)
);
GO
CREATE TABLE catalog.SubtitleTracks (
 SubtitleTrackId bigint IDENTITY(1,1) CONSTRAINT PK_SubtitleTracks PRIMARY KEY,
 MediaId bigint NOT NULL,
 LanguageCode varchar(20) NOT NULL,
 StorageKey nvarchar(600) NOT NULL,
 FormatCode varchar(12) NOT NULL DEFAULT 'VTT',
 CONSTRAINT FK_SubtitleTracks_Media FOREIGN KEY(MediaId) REFERENCES catalog.MediaAssets(MediaId),
 CONSTRAINT CK_SubtitleTracks_Format CHECK (FormatCode IN ('VTT','SRT'))
);
GO
CREATE TABLE catalog.SectionMedia (
 SectionId bigint NOT NULL,
 MediaId bigint NOT NULL,
 DisplayOrder int NOT NULL,
 IsRequired bit NOT NULL DEFAULT 1,
 CONSTRAINT PK_SectionMedia PRIMARY KEY(SectionId,MediaId),
 CONSTRAINT FK_SectionMedia_Section FOREIGN KEY(SectionId) REFERENCES catalog.CourseSections(SectionId),
 CONSTRAINT FK_SectionMedia_Media FOREIGN KEY(MediaId) REFERENCES catalog.MediaAssets(MediaId),
 CONSTRAINT UQ_SectionMedia_DisplayOrder UNIQUE(SectionId,DisplayOrder)
);
GO
CREATE TABLE catalog.CourseMaterials (
 MaterialId bigint IDENTITY(1,1) CONSTRAINT PK_CourseMaterials PRIMARY KEY,
 SectionId bigint NOT NULL,
 Title nvarchar(300) NOT NULL,
 StorageKey nvarchar(600) NOT NULL,
 MimeType nvarchar(120) NOT NULL,
 Sha256 varbinary(32) NULL,
 IsPublished bit NOT NULL DEFAULT 0,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_CourseMaterials_Section FOREIGN KEY(SectionId) REFERENCES catalog.CourseSections(SectionId)
);
GO
CREATE TABLE catalog.CoursePassingRules (
 PassingRuleId bigint IDENTITY(1,1) CONSTRAINT PK_CoursePassingRules PRIMARY KEY,
 CourseId bigint NOT NULL,
 RuleVersion int NOT NULL,
 RequiredViewingSeconds int NOT NULL,
 PassingScore decimal(6,2) NULL,
 RequireExam bit NOT NULL DEFAULT 1,
 EffectiveAt datetime2(3) NOT NULL,
 RetiredAt datetime2(3) NULL,
 CreatedBy bigint NOT NULL,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_CoursePassingRules_Course FOREIGN KEY(CourseId) REFERENCES catalog.Courses(CourseId),
 CONSTRAINT FK_CoursePassingRules_Creator FOREIGN KEY(CreatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT UQ_CoursePassingRules_Version UNIQUE(CourseId,RuleVersion),
 CONSTRAINT CK_CoursePassingRules_Seconds CHECK (RequiredViewingSeconds >= 0),
 CONSTRAINT CK_CoursePassingRules_Score CHECK (PassingScore IS NULL OR PassingScore BETWEEN 0 AND 100),
 CONSTRAINT CK_CoursePassingRules_Window CHECK (RetiredAt IS NULL OR EffectiveAt < RetiredAt)
);
GO
CREATE TABLE identity_core.CourseRoleScopes (
 UserId bigint NOT NULL,
 RoleId int NOT NULL,
 CourseId bigint NOT NULL,
 CONSTRAINT PK_CourseRoleScopes PRIMARY KEY(UserId,RoleId,CourseId),
 CONSTRAINT FK_CourseRoleScopes_UserRole FOREIGN KEY(UserId,RoleId) REFERENCES identity_core.UserRoles(UserId,RoleId),
 CONSTRAINT FK_CourseRoleScopes_Course FOREIGN KEY(CourseId) REFERENCES catalog.Courses(CourseId)
);
GO

-- 03 Enrollment and verified learning intervals
CREATE TABLE study.Enrollments (
 EnrollmentId bigint IDENTITY(1,1) CONSTRAINT PK_Enrollments PRIMARY KEY,
 UserId bigint NOT NULL,
 CourseId bigint NOT NULL,
 EnrollmentStatus varchar(20) NOT NULL DEFAULT 'ENROLLED',
 EnrolledAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CancelledAt datetime2(3) NULL,
 CONSTRAINT FK_Enrollments_Users FOREIGN KEY(UserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT FK_Enrollments_Courses FOREIGN KEY(CourseId) REFERENCES catalog.Courses(CourseId),
 CONSTRAINT CK_Enrollments_Status CHECK (EnrollmentStatus IN ('ENROLLED','CANCELLED','COMPLETED'))
);
GO
CREATE UNIQUE INDEX UX_Enrollments_Current ON study.Enrollments(UserId,CourseId) WHERE EnrollmentStatus IN ('ENROLLED','COMPLETED');
GO
CREATE TABLE study.EnrollmentEvents (
 EnrollmentEventId bigint IDENTITY(1,1) CONSTRAINT PK_EnrollmentEvents PRIMARY KEY,
 EnrollmentId bigint NOT NULL,
 EventType varchar(30) NOT NULL,
 ActorUserId bigint NULL,
 OccurredAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 Reason nvarchar(500) NULL,
 CONSTRAINT FK_EnrollmentEvents_Enrollment FOREIGN KEY(EnrollmentId) REFERENCES study.Enrollments(EnrollmentId),
 CONSTRAINT FK_EnrollmentEvents_Actor FOREIGN KEY(ActorUserId) REFERENCES identity_core.Users(UserId)
);
GO
CREATE TABLE study.ViewingSessions (
 ViewingSessionId bigint IDENTITY(1,1) CONSTRAINT PK_ViewingSessions PRIMARY KEY,
 EnrollmentId bigint NOT NULL,
 MediaId bigint NOT NULL,
 SessionKey uniqueidentifier NOT NULL DEFAULT NEWID() CONSTRAINT UQ_ViewingSessions_Key UNIQUE,
 StartedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 EndedAt datetime2(3) NULL,
 LastHeartbeatAt datetime2(3) NULL,
 CONSTRAINT FK_ViewingSessions_Enrollment FOREIGN KEY(EnrollmentId) REFERENCES study.Enrollments(EnrollmentId),
 CONSTRAINT FK_ViewingSessions_Media FOREIGN KEY(MediaId) REFERENCES catalog.MediaAssets(MediaId),
 CONSTRAINT CK_ViewingSessions_Time CHECK (EndedAt IS NULL OR StartedAt <= EndedAt)
);
GO
CREATE INDEX IX_ViewingSessions_EnrollmentMedia ON study.ViewingSessions(EnrollmentId,MediaId,StartedAt);
GO
CREATE TABLE study.HeartbeatEvents (
 HeartbeatId bigint IDENTITY(1,1) CONSTRAINT PK_HeartbeatEvents PRIMARY KEY,
 ViewingSessionId bigint NOT NULL,
 RequestId uniqueidentifier NOT NULL,
 ClientPositionMs bigint NOT NULL,
 PlaybackState varchar(18) NOT NULL,
 ServerReceivedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 IsAccepted bit NOT NULL DEFAULT 0,
 RejectionCode varchar(60) NULL,
 CONSTRAINT FK_HeartbeatEvents_Session FOREIGN KEY(ViewingSessionId) REFERENCES study.ViewingSessions(ViewingSessionId),
 CONSTRAINT UQ_HeartbeatEvents_Request UNIQUE(RequestId),
 CONSTRAINT CK_HeartbeatEvents_Pos CHECK (ClientPositionMs >= 0),
 CONSTRAINT CK_HeartbeatEvents_State CHECK (PlaybackState IN ('PLAYING','PAUSED','SEEK','ENDED','BUFFERING'))
);
GO
CREATE INDEX IX_HeartbeatEvents_SessionTime ON study.HeartbeatEvents(ViewingSessionId,ServerReceivedAt);
GO
-- This stores validated intervals, NOT already-unique union seconds. App service merges overlap per user/course/media.
CREATE TABLE study.ValidatedViewingIntervals (
 IntervalId bigint IDENTITY(1,1) CONSTRAINT PK_ValidatedViewingIntervals PRIMARY KEY,
 ViewingSessionId bigint NOT NULL,
 StartSecond int NOT NULL,
 EndSecond int NOT NULL,
 VerifiedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 VerificationVersion varchar(30) NOT NULL,
 CONSTRAINT FK_ValidatedViewingIntervals_Session FOREIGN KEY(ViewingSessionId) REFERENCES study.ViewingSessions(ViewingSessionId),
 CONSTRAINT CK_ValidatedViewingIntervals_Range CHECK (StartSecond >= 0 AND EndSecond > StartSecond)
);
GO
CREATE INDEX IX_ValidatedViewingIntervals_SessionRange ON study.ValidatedViewingIntervals(ViewingSessionId,StartSecond,EndSecond);
GO
CREATE TABLE study.ViewingAdjustments (
 ViewingAdjustmentId bigint IDENTITY(1,1) CONSTRAINT PK_ViewingAdjustments PRIMARY KEY,
 EnrollmentId bigint NOT NULL,
 MediaId bigint NULL,
 AdjustedSeconds int NOT NULL,
 Reason nvarchar(1000) NOT NULL,
 ApprovedBy bigint NOT NULL,
 ApprovedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_ViewingAdjustments_Enrollment FOREIGN KEY(EnrollmentId) REFERENCES study.Enrollments(EnrollmentId),
 CONSTRAINT FK_ViewingAdjustments_Media FOREIGN KEY(MediaId) REFERENCES catalog.MediaAssets(MediaId),
 CONSTRAINT FK_ViewingAdjustments_Approver FOREIGN KEY(ApprovedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_ViewingAdjustments_NotZero CHECK (AdjustedSeconds <> 0)
);
GO

-- 04 Exams / immutable question and attempt snapshots
CREATE TABLE assessment.QuestionBanks (
 BankId bigint IDENTITY(1,1) CONSTRAINT PK_QuestionBanks PRIMARY KEY,
 CourseId bigint NOT NULL,
 BankName nvarchar(200) NOT NULL,
 IsEnabled bit NOT NULL DEFAULT 1,
 CONSTRAINT FK_QuestionBanks_Course FOREIGN KEY(CourseId) REFERENCES catalog.Courses(CourseId)
);
GO
CREATE TABLE assessment.Questions (
 QuestionId bigint IDENTITY(1,1) CONSTRAINT PK_Questions PRIMARY KEY,
 BankId bigint NOT NULL,
 QuestionStatus varchar(20) NOT NULL DEFAULT 'DRAFT',
 CONSTRAINT FK_Questions_Bank FOREIGN KEY(BankId) REFERENCES assessment.QuestionBanks(BankId),
 CONSTRAINT CK_Questions_Status CHECK (QuestionStatus IN ('DRAFT','PUBLISHED','ARCHIVED'))
);
GO
CREATE TABLE assessment.QuestionVersions (
 QuestionVersionId bigint IDENTITY(1,1) CONSTRAINT PK_QuestionVersions PRIMARY KEY,
 QuestionId bigint NOT NULL,
 VersionNo int NOT NULL,
 QuestionType varchar(20) NOT NULL,
 PromptText nvarchar(max) NOT NULL,
 OptionsJson nvarchar(max) NULL,
 AnswerKeyJson nvarchar(max) NOT NULL,
 MaxPoints decimal(8,2) NOT NULL,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_QuestionVersions_Question FOREIGN KEY(QuestionId) REFERENCES assessment.Questions(QuestionId),
 CONSTRAINT UQ_QuestionVersions_No UNIQUE(QuestionId,VersionNo),
 CONSTRAINT CK_QuestionVersions_Type CHECK (QuestionType IN ('SINGLE','TRUE_FALSE')),
 CONSTRAINT CK_QuestionVersions_Options CHECK (OptionsJson IS NULL OR ISJSON(OptionsJson)=1),
 CONSTRAINT CK_QuestionVersions_Key CHECK (ISJSON(AnswerKeyJson)=1),
 CONSTRAINT CK_QuestionVersions_Points CHECK (MaxPoints > 0)
);
GO
CREATE TABLE assessment.Exams (
 ExamId bigint IDENTITY(1,1) CONSTRAINT PK_Exams PRIMARY KEY,
 CourseId bigint NOT NULL,
 ExamName nvarchar(200) NOT NULL,
 ExamStatus varchar(20) NOT NULL DEFAULT 'DRAFT',
 CONSTRAINT FK_Exams_Course FOREIGN KEY(CourseId) REFERENCES catalog.Courses(CourseId),
 CONSTRAINT CK_Exams_Status CHECK (ExamStatus IN ('DRAFT','PUBLISHED','ARCHIVED'))
);
GO
CREATE TABLE assessment.ExamRules (
 ExamRuleId bigint IDENTITY(1,1) CONSTRAINT PK_ExamRules PRIMARY KEY,
 ExamId bigint NOT NULL,
 RuleVersion int NOT NULL,
 QuestionCount int NOT NULL,
 MaxAttempts int NULL,
 TimeLimitSeconds int NULL,
 ScoreSelectionPolicy varchar(20) NULL, -- D-EXAM-01 intentionally NULL until approved
 EffectiveAt datetime2(3) NOT NULL,
 CONSTRAINT FK_ExamRules_Exam FOREIGN KEY(ExamId) REFERENCES assessment.Exams(ExamId),
 CONSTRAINT UQ_ExamRules_Version UNIQUE(ExamId,RuleVersion),
 CONSTRAINT CK_ExamRules_Count CHECK (QuestionCount > 0),
 CONSTRAINT CK_ExamRules_Attempts CHECK (MaxAttempts IS NULL OR MaxAttempts > 0),
 CONSTRAINT CK_ExamRules_Limit CHECK (TimeLimitSeconds IS NULL OR TimeLimitSeconds > 0),
 CONSTRAINT CK_ExamRules_Policy CHECK (ScoreSelectionPolicy IS NULL OR ScoreSelectionPolicy IN ('HIGHEST','LATEST','FIRST','AVERAGE'))
);
GO
CREATE TABLE assessment.ExamAttempts (
 AttemptId bigint IDENTITY(1,1) CONSTRAINT PK_ExamAttempts PRIMARY KEY,
 ExamId bigint NOT NULL,
 ExamRuleId bigint NOT NULL,
 EnrollmentId bigint NOT NULL,
 RequestId uniqueidentifier NOT NULL CONSTRAINT UQ_ExamAttempts_Request UNIQUE,
 AttemptStatus varchar(20) NOT NULL DEFAULT 'IN_PROGRESS',
 StartedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 SubmittedAt datetime2(3) NULL,
 ScoredAt datetime2(3) NULL,
 TotalScore decimal(8,2) NULL,
 MaxPossibleScore decimal(8,2) NULL,
 CONSTRAINT FK_ExamAttempts_Exam FOREIGN KEY(ExamId) REFERENCES assessment.Exams(ExamId),
 CONSTRAINT FK_ExamAttempts_Rule FOREIGN KEY(ExamRuleId) REFERENCES assessment.ExamRules(ExamRuleId),
 CONSTRAINT FK_ExamAttempts_Enrollment FOREIGN KEY(EnrollmentId) REFERENCES study.Enrollments(EnrollmentId),
 CONSTRAINT CK_ExamAttempts_Status CHECK (AttemptStatus IN ('IN_PROGRESS','SUBMITTED','SCORED','VOID')),
 CONSTRAINT CK_ExamAttempts_Score CHECK (TotalScore IS NULL OR TotalScore >= 0),
 CONSTRAINT CK_ExamAttempts_MaxScore CHECK (MaxPossibleScore IS NULL OR MaxPossibleScore > 0)
);
GO
CREATE INDEX IX_ExamAttempts_Enrollment ON assessment.ExamAttempts(EnrollmentId,StartedAt);
GO
CREATE TABLE assessment.AttemptQuestions (
 AttemptQuestionId bigint IDENTITY(1,1) CONSTRAINT PK_AttemptQuestions PRIMARY KEY,
 AttemptId bigint NOT NULL,
 QuestionVersionId bigint NOT NULL,
 DisplayOrder int NOT NULL,
 PromptSnapshot nvarchar(max) NOT NULL,
 OptionsSnapshotJson nvarchar(max) NULL,
 MaxPointsSnapshot decimal(8,2) NOT NULL,
 -- Answer keys should be protected and excluded from student-facing API.
 AnswerKeySnapshotJson nvarchar(max) NOT NULL,
 CONSTRAINT FK_AttemptQuestions_Attempt FOREIGN KEY(AttemptId) REFERENCES assessment.ExamAttempts(AttemptId),
 CONSTRAINT FK_AttemptQuestions_QVersion FOREIGN KEY(QuestionVersionId) REFERENCES assessment.QuestionVersions(QuestionVersionId),
 CONSTRAINT UQ_AttemptQuestions_Order UNIQUE(AttemptId,DisplayOrder),
 CONSTRAINT CK_AttemptQuestions_Options CHECK (OptionsSnapshotJson IS NULL OR ISJSON(OptionsSnapshotJson)=1),
 CONSTRAINT CK_AttemptQuestions_AnswerKey CHECK (ISJSON(AnswerKeySnapshotJson)=1)
);
GO
CREATE TABLE assessment.AttemptAnswers (
 AttemptAnswerId bigint IDENTITY(1,1) CONSTRAINT PK_AttemptAnswers PRIMARY KEY,
 AttemptQuestionId bigint NOT NULL CONSTRAINT UQ_AttemptAnswers_Question UNIQUE,
 AnswerJson nvarchar(max) NOT NULL,
 AwardedPoints decimal(8,2) NULL,
 AnsweredAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_AttemptAnswers_Question FOREIGN KEY(AttemptQuestionId) REFERENCES assessment.AttemptQuestions(AttemptQuestionId),
 CONSTRAINT CK_AttemptAnswers_Json CHECK (ISJSON(AnswerJson)=1),
 CONSTRAINT CK_AttemptAnswers_Points CHECK (AwardedPoints IS NULL OR AwardedPoints >= 0)
);
GO
CREATE TABLE study.CourseProgress (
 EnrollmentId bigint NOT NULL CONSTRAINT PK_CourseProgress PRIMARY KEY,
 PassingRuleId bigint NULL,
 EffectiveViewedSeconds int NOT NULL DEFAULT 0,
 SelectedScore decimal(8,2) NULL,
 ScorePolicyVersionId bigint NULL,
 SourceAttemptId bigint NULL,
 ProgressStatus varchar(20) NOT NULL DEFAULT 'IN_PROGRESS',
 LastComputedAt datetime2(3) NULL,
 RowVer rowversion NOT NULL,
 CONSTRAINT FK_CourseProgress_Enrollment FOREIGN KEY(EnrollmentId) REFERENCES study.Enrollments(EnrollmentId),
 CONSTRAINT FK_CourseProgress_PassingRule FOREIGN KEY(PassingRuleId) REFERENCES catalog.CoursePassingRules(PassingRuleId),
 CONSTRAINT FK_CourseProgress_ExamRule FOREIGN KEY(ScorePolicyVersionId) REFERENCES assessment.ExamRules(ExamRuleId),
 CONSTRAINT FK_CourseProgress_SourceAttempt FOREIGN KEY(SourceAttemptId) REFERENCES assessment.ExamAttempts(AttemptId),
 CONSTRAINT CK_CourseProgress_Seconds CHECK (EffectiveViewedSeconds >= 0),
 CONSTRAINT CK_CourseProgress_Status CHECK (ProgressStatus IN ('IN_PROGRESS','ELIGIBLE','COMPLETED','REVOKED'))
);
GO

-- 05 Completion evaluations and cert issuance / next-day mail
CREATE TABLE certification.CompletionEvaluations (
 EvaluationId bigint IDENTITY(1,1) CONSTRAINT PK_CompletionEvaluations PRIMARY KEY,
 EnrollmentId bigint NOT NULL,
 PassingRuleId bigint NOT NULL,
 ViewedSecondsSnapshot int NOT NULL,
 ScoreSnapshot decimal(8,2) NULL,
 ScorePolicySnapshot varchar(20) NULL,
 SourceAttemptId bigint NULL,
 IsPassed bit NOT NULL,
 EvaluatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 ReasonCode varchar(60) NULL,
 CONSTRAINT FK_CompletionEvaluations_Enrollment FOREIGN KEY(EnrollmentId) REFERENCES study.Enrollments(EnrollmentId),
 CONSTRAINT FK_CompletionEvaluations_Rule FOREIGN KEY(PassingRuleId) REFERENCES catalog.CoursePassingRules(PassingRuleId),
 CONSTRAINT FK_CompletionEvaluations_Attempt FOREIGN KEY(SourceAttemptId) REFERENCES assessment.ExamAttempts(AttemptId),
 CONSTRAINT CK_CompletionEvaluations_Seconds CHECK (ViewedSecondsSnapshot >= 0)
);
GO
CREATE TABLE certification.Certificates (
 CertificateId bigint IDENTITY(1,1) CONSTRAINT PK_Certificates PRIMARY KEY,
 EvaluationId bigint NOT NULL,
 CertificateNo varchar(100) NOT NULL CONSTRAINT UQ_Certificates_No UNIQUE,
 IssuedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 RevokedAt datetime2(3) NULL,
 RevocationReason nvarchar(1000) NULL,
 PdfStorageKey nvarchar(600) NULL,
 CONSTRAINT FK_Certificates_Evaluation FOREIGN KEY(EvaluationId) REFERENCES certification.CompletionEvaluations(EvaluationId),
 CONSTRAINT UQ_Certificates_Evaluation UNIQUE(EvaluationId)
);
GO
CREATE TABLE certification.CertificateEvents (
 CertificateEventId bigint IDENTITY(1,1) CONSTRAINT PK_CertificateEvents PRIMARY KEY,
 CertificateId bigint NOT NULL,
 EventType varchar(30) NOT NULL,
 ActorUserId bigint NULL,
 EventAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 Reason nvarchar(1000) NULL,
 CONSTRAINT FK_CertificateEvents_Certificate FOREIGN KEY(CertificateId) REFERENCES certification.Certificates(CertificateId),
 CONSTRAINT FK_CertificateEvents_Actor FOREIGN KEY(ActorUserId) REFERENCES identity_core.Users(UserId)
);
GO
CREATE TABLE certification.CertificateEmailJobs (
 CertificateEmailJobId bigint IDENTITY(1,1) CONSTRAINT PK_CertificateEmailJobs PRIMARY KEY,
 CertificateId bigint NOT NULL,
 DeliveryType varchar(20) NOT NULL DEFAULT 'NEXT_DAY',
 ScheduledAt datetime2(3) NOT NULL,
 Status varchar(20) NOT NULL DEFAULT 'PENDING',
 AttemptCount int NOT NULL DEFAULT 0,
 SentAt datetime2(3) NULL,
 LastError nvarchar(1000) NULL,
 DedupKey varchar(120) NOT NULL CONSTRAINT UQ_CertificateEmailJobs_Dedup UNIQUE,
 CONSTRAINT FK_CertificateEmailJobs_Certificate FOREIGN KEY(CertificateId) REFERENCES certification.Certificates(CertificateId),
 CONSTRAINT CK_CertificateEmailJobs_Type CHECK (DeliveryType IN ('NEXT_DAY','MANUAL_RESEND')),
 CONSTRAINT CK_CertificateEmailJobs_Status CHECK (Status IN ('PENDING','PROCESSING','SENT','FAILED','CANCELLED')),
 CONSTRAINT CK_CertificateEmailJobs_Attempts CHECK (AttemptCount >= 0)
);
GO

-- 06 Content CRUD: announcements, FAQ, downloads
CREATE TABLE content_core.Announcements (
 AnnouncementId bigint IDENTITY(1,1) CONSTRAINT PK_Announcements PRIMARY KEY,
 Title nvarchar(300) NOT NULL,
 Body nvarchar(max) NOT NULL,
 PublishStatus varchar(20) NOT NULL DEFAULT 'DRAFT',
 PublishAt datetime2(3) NULL,
 UpdatedBy bigint NOT NULL,
 UpdatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_Announcements_Editor FOREIGN KEY(UpdatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_Announcements_Status CHECK (PublishStatus IN ('DRAFT','PUBLISHED','ARCHIVED'))
);
GO
CREATE TABLE content_core.FAQs (
 FaqId bigint IDENTITY(1,1) CONSTRAINT PK_FAQs PRIMARY KEY,
 CategoryName nvarchar(120) NULL,
 Question nvarchar(500) NOT NULL,
 Answer nvarchar(max) NOT NULL,
 SortOrder int NOT NULL DEFAULT 0,
 PublishStatus varchar(20) NOT NULL DEFAULT 'DRAFT',
 UpdatedBy bigint NOT NULL,
 UpdatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_FAQs_Editor FOREIGN KEY(UpdatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_FAQs_Status CHECK (PublishStatus IN ('DRAFT','PUBLISHED','ARCHIVED'))
);
GO
CREATE TABLE content_core.Downloads (
 DownloadId bigint IDENTITY(1,1) CONSTRAINT PK_Downloads PRIMARY KEY,
 Title nvarchar(300) NOT NULL,
 Description nvarchar(max) NULL,
 StorageKey nvarchar(600) NOT NULL,
 MimeType nvarchar(120) NOT NULL,
 Sha256 varbinary(32) NULL,
 PublishStatus varchar(20) NOT NULL DEFAULT 'DRAFT',
 UpdatedBy bigint NOT NULL,
 UpdatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_Downloads_Editor FOREIGN KEY(UpdatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_Downloads_Status CHECK (PublishStatus IN ('DRAFT','PUBLISHED','ARCHIVED'))
);
GO

-- 07 Async operations: do not block request/response for HLS encode, reports, mail
CREATE TABLE operations.BackgroundJobs (
 JobId bigint IDENTITY(1,1) CONSTRAINT PK_BackgroundJobs PRIMARY KEY,
 JobType varchar(60) NOT NULL,
 PayloadJson nvarchar(max) NOT NULL,
 DedupKey varchar(160) NOT NULL CONSTRAINT UQ_BackgroundJobs_Dedup UNIQUE,
 JobStatus varchar(20) NOT NULL DEFAULT 'QUEUED',
 AvailableAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 LockedUntil datetime2(3) NULL,
 WorkerKey varchar(100) NULL,
 AttemptCount int NOT NULL DEFAULT 0,
 MaxAttempts int NOT NULL DEFAULT 5,
 LastError nvarchar(2000) NULL,
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CompletedAt datetime2(3) NULL,
 CONSTRAINT CK_BackgroundJobs_Json CHECK (ISJSON(PayloadJson)=1),
 CONSTRAINT CK_BackgroundJobs_Status CHECK (JobStatus IN ('QUEUED','RUNNING','SUCCEEDED','FAILED','DEAD','CANCELLED')),
 CONSTRAINT CK_BackgroundJobs_Attempts CHECK (AttemptCount >= 0 AND MaxAttempts > 0)
);
GO
CREATE INDEX IX_BackgroundJobs_Ready ON operations.BackgroundJobs(JobStatus,AvailableAt,LockedUntil);
GO
CREATE TABLE operations.MediaUploadSessions (
 UploadId bigint IDENTITY(1,1) CONSTRAINT PK_MediaUploadSessions PRIMARY KEY,
 MediaId bigint NOT NULL,
 UploadKey uniqueidentifier NOT NULL DEFAULT NEWID() CONSTRAINT UQ_MediaUploadSessions_Key UNIQUE,
 TotalChunks int NOT NULL,
 TotalBytes bigint NOT NULL,
 Status varchar(20) NOT NULL DEFAULT 'OPEN',
 CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_MediaUploadSessions_Media FOREIGN KEY(MediaId) REFERENCES catalog.MediaAssets(MediaId),
 CONSTRAINT CK_MediaUploadSessions_Chunks CHECK (TotalChunks > 0 AND TotalBytes > 0),
 CONSTRAINT CK_MediaUploadSessions_Status CHECK (Status IN ('OPEN','COMPLETE','FAILED','ABORTED'))
);
GO
CREATE TABLE operations.MediaUploadChunks (
 UploadId bigint NOT NULL,
 ChunkNo int NOT NULL,
 ChunkBytes bigint NOT NULL,
 ChunkSha256 varbinary(32) NOT NULL,
 ReceivedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT PK_MediaUploadChunks PRIMARY KEY(UploadId,ChunkNo),
 CONSTRAINT FK_MediaUploadChunks_Upload FOREIGN KEY(UploadId) REFERENCES operations.MediaUploadSessions(UploadId),
 CONSTRAINT CK_MediaUploadChunks_Number CHECK (ChunkNo >= 0 AND ChunkBytes > 0)
);
GO
CREATE TABLE operations.ReportJobs (
 ReportJobId bigint IDENTITY(1,1) CONSTRAINT PK_ReportJobs PRIMARY KEY,
 RequestedBy bigint NOT NULL,
 ReportType varchar(80) NOT NULL,
 RequestFiltersJson nvarchar(max) NOT NULL,
 TemplateVersion varchar(50) NULL, -- D-EXPORT-01
 BackgroundJobId bigint NULL,
 OutputStorageKey nvarchar(600) NULL,
 RequestedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CompletedAt datetime2(3) NULL,
 CONSTRAINT FK_ReportJobs_User FOREIGN KEY(RequestedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT FK_ReportJobs_Job FOREIGN KEY(BackgroundJobId) REFERENCES operations.BackgroundJobs(JobId),
 CONSTRAINT CK_ReportJobs_Json CHECK (ISJSON(RequestFiltersJson)=1)
);
GO
CREATE TABLE operations.MailOutbox (
 MailId bigint IDENTITY(1,1) CONSTRAINT PK_MailOutbox PRIMARY KEY,
 RecipientUserId bigint NOT NULL,
 TemplateCode varchar(80) NOT NULL,
 TemplateVersion int NOT NULL,
 CorrelationKey varchar(160) NOT NULL CONSTRAINT UQ_MailOutbox_Key UNIQUE,
 PlannedAt datetime2(3) NOT NULL,
 Status varchar(20) NOT NULL DEFAULT 'PENDING',
 AttemptCount int NOT NULL DEFAULT 0,
 ProviderMessageId nvarchar(200) NULL,
 SentAt datetime2(3) NULL,
 CONSTRAINT FK_MailOutbox_User FOREIGN KEY(RecipientUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_MailOutbox_Status CHECK (Status IN ('PENDING','PROCESSING','SENT','FAILED','CANCELLED')),
 CONSTRAINT CK_MailOutbox_Attempts CHECK (AttemptCount >= 0)
);
GO

-- 08 Governance. DB constraints alone do NOT guarantee append-only / tamper evidence.
CREATE TABLE governance.AuditEvents (
 AuditId bigint IDENTITY(1,1) CONSTRAINT PK_AuditEvents PRIMARY KEY,
 CorrelationId uniqueidentifier NULL,
 ActorUserId bigint NULL,
 ActionCode varchar(120) NOT NULL,
 EntityType varchar(120) NOT NULL,
 EntityId nvarchar(120) NOT NULL,
 BeforeJson nvarchar(max) NULL,
 AfterJson nvarchar(max) NULL,
 Reason nvarchar(1000) NULL,
 IpAddress varchar(45) NULL,
 ResultCode varchar(40) NOT NULL,
 OccurredAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_AuditEvents_Actor FOREIGN KEY(ActorUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_AuditEvents_Before CHECK (BeforeJson IS NULL OR ISJSON(BeforeJson)=1),
 CONSTRAINT CK_AuditEvents_After CHECK (AfterJson IS NULL OR ISJSON(AfterJson)=1)
);
GO
CREATE INDEX IX_AuditEvents_Target ON governance.AuditEvents(EntityType,EntityId,OccurredAt);
GO
CREATE INDEX IX_AuditEvents_Actor ON governance.AuditEvents(ActorUserId,OccurredAt);
GO
CREATE TABLE governance.ExportEvents (
 ExportEventId bigint IDENTITY(1,1) CONSTRAINT PK_ExportEvents PRIMARY KEY,
 ReportJobId bigint NULL,
 ActorUserId bigint NOT NULL,
 ExportType varchar(80) NOT NULL,
 TemplateVersion varchar(50) NULL,
 RowCount int NULL,
 ExportedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_ExportEvents_Report FOREIGN KEY(ReportJobId) REFERENCES operations.ReportJobs(ReportJobId),
 CONSTRAINT FK_ExportEvents_User FOREIGN KEY(ActorUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_ExportEvents_Rows CHECK (RowCount IS NULL OR RowCount >= 0)
);
GO
CREATE TABLE governance.DeletionRequests (
 DeletionRequestId bigint IDENTITY(1,1) CONSTRAINT PK_DeletionRequests PRIMARY KEY,
 SubjectUserId bigint NULL,
 RequesterUserId bigint NULL,
 RequestType varchar(30) NOT NULL,
 RequestStatus varchar(30) NOT NULL DEFAULT 'REQUESTED',
 LegalBasisCode varchar(100) NULL,
 RequestedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 ReviewedAt datetime2(3) NULL,
 CONSTRAINT FK_DeletionRequests_Subject FOREIGN KEY(SubjectUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT FK_DeletionRequests_Requester FOREIGN KEY(RequesterUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_DeletionRequests_Type CHECK (RequestType IN ('DEACTIVATE','ANONYMIZE','ERASE')),
 CONSTRAINT CK_DeletionRequests_Status CHECK (RequestStatus IN ('REQUESTED','REVIEWING','APPROVED','REJECTED','EXECUTING','DONE','PARTIAL_FAILED'))
);
GO
CREATE TABLE governance.DeletionApprovals (
 DeletionApprovalId bigint IDENTITY(1,1) CONSTRAINT PK_DeletionApprovals PRIMARY KEY,
 DeletionRequestId bigint NOT NULL,
 ReviewerUserId bigint NOT NULL,
 Decision varchar(20) NOT NULL,
 DecisionReason nvarchar(1000) NOT NULL,
 DecidedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_DeletionApprovals_Request FOREIGN KEY(DeletionRequestId) REFERENCES governance.DeletionRequests(DeletionRequestId),
 CONSTRAINT FK_DeletionApprovals_Reviewer FOREIGN KEY(ReviewerUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_DeletionApprovals_Decision CHECK (Decision IN ('APPROVE','REJECT'))
);
GO
-- Deliberately NO FK to deleted subject: minimal isolated evidence must survive physical erasure.
CREATE TABLE governance.DeletionExecutionEvents (
 DeletionEventId bigint IDENTITY(1,1) CONSTRAINT PK_DeletionExecutionEvents PRIMARY KEY,
 OperationKey uniqueidentifier NOT NULL CONSTRAINT UQ_DeletionExecutionEvents_Key UNIQUE,
 RequestReference uniqueidentifier NOT NULL,
 EntityType varchar(100) NOT NULL,
 NonReversibleReferenceHash varbinary(32) NULL,
 ActionTaken varchar(40) NOT NULL,
 ResultCode varchar(40) NOT NULL,
 ExecutedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 EvidenceDigest varbinary(32) NULL
);
GO
CREATE TABLE governance.DataRetentionPolicies (
 RetentionPolicyId int IDENTITY(1,1) CONSTRAINT PK_DataRetentionPolicies PRIMARY KEY,
 DataCategory varchar(100) NOT NULL,
 PolicyVersion int NOT NULL,
 RetainDays int NULL,
 HandlingAction varchar(30) NOT NULL,
 EffectiveAt datetime2(3) NOT NULL,
 ApprovedReference nvarchar(300) NULL,
 CONSTRAINT UQ_DataRetentionPolicies_Version UNIQUE(DataCategory,PolicyVersion),
 CONSTRAINT CK_DataRetentionPolicies_Days CHECK (RetainDays IS NULL OR RetainDays >= 0),
 CONSTRAINT CK_DataRetentionPolicies_Action CHECK (HandlingAction IN ('RETAIN','ARCHIVE','ANONYMIZE','ERASE'))
);
GO
CREATE TABLE governance.SystemSettings (
 SettingKey varchar(120) NOT NULL CONSTRAINT PK_SystemSettings PRIMARY KEY,
 ValueJson nvarchar(max) NOT NULL,
 UpdatedBy bigint NOT NULL,
 UpdatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_SystemSettings_Editor FOREIGN KEY(UpdatedBy) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_SystemSettings_Value CHECK (ISJSON(ValueJson)=1)
);
GO
CREATE TABLE governance.BackupRuns (
 BackupRunId bigint IDENTITY(1,1) CONSTRAINT PK_BackupRuns PRIMARY KEY,
 BackupType varchar(30) NOT NULL,
 StartedAt datetime2(3) NOT NULL,
 FinishedAt datetime2(3) NULL,
 RunStatus varchar(20) NOT NULL,
 BackupReference nvarchar(600) NULL,
 VerifyResult nvarchar(400) NULL
);
GO
CREATE TABLE governance.SecurityEvents (
 SecurityEventId bigint IDENTITY(1,1) CONSTRAINT PK_SecurityEvents PRIMARY KEY,
 EventCode varchar(100) NOT NULL,
 Severity varchar(15) NOT NULL,
 ActorUserId bigint NULL,
 CorrelationId uniqueidentifier NULL,
 EventAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 DetailCode nvarchar(400) NULL,
 CONSTRAINT FK_SecurityEvents_Actor FOREIGN KEY(ActorUserId) REFERENCES identity_core.Users(UserId),
 CONSTRAINT CK_SecurityEvents_Severity CHECK (Severity IN ('INFO','LOW','MEDIUM','HIGH','CRITICAL'))
);
GO
/* CANDIDATE ONLY; no CREATE TABLE for M10 or LEARN-02/03 without written D-SURVEY-01/D-LEARN-01.
M10: Surveys, SurveyVersions, SurveyQuestions, SurveyEligibility, SurveyResponses (anonymous separation).
LEARN: LearningEvents, EventParticipants, AttendanceIntervals, EventPlaybackSessions,
       EventEvidence, LearningCreditLedger, LearningApprovals.
*/
