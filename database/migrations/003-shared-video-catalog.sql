BEGIN TRANSACTION;
GO

ALTER TABLE [PlaybackGrants] ADD [CourseId] int NULL;
GO

ALTER TABLE [PlaybackGrants] ADD [VideoId] int NULL;
GO

DECLARE @var0 sysname;
SELECT @var0 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[MediaJobs]') AND [c].[name] = N'CourseId');
IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [MediaJobs] DROP CONSTRAINT [' + @var0 + '];');
ALTER TABLE [MediaJobs] ALTER COLUMN [CourseId] int NULL;
GO

ALTER TABLE [MediaJobs] ADD [VideoId] int NULL;
GO

ALTER TABLE [Courses] ADD [Capacity] int NOT NULL DEFAULT 0;
GO

ALTER TABLE [Courses] ADD [Classroom] nvarchar(max) NOT NULL DEFAULT N'';
GO

ALTER TABLE [Courses] ADD [Code] nvarchar(40) NULL;
GO

ALTER TABLE [Courses] ADD [EndsAt] datetime2 NULL;
GO

ALTER TABLE [Courses] ADD [Hours] decimal(8,2) NOT NULL DEFAULT 0.0;
GO

ALTER TABLE [Courses] ADD [Instructor] nvarchar(max) NOT NULL DEFAULT N'';
GO

ALTER TABLE [Courses] ADD [Organizer] nvarchar(max) NOT NULL DEFAULT N'';
GO

ALTER TABLE [Courses] ADD [PublishDate] datetime2 NULL;
GO

ALTER TABLE [Courses] ADD [RegistrationDeadline] datetime2 NULL;
GO

ALTER TABLE [Courses] ADD [StartsAt] datetime2 NULL;
GO

ALTER TABLE [Courses] ADD [Subcategory] nvarchar(max) NOT NULL DEFAULT N'';
GO

ALTER TABLE [Courses] ADD [Tag] nvarchar(max) NOT NULL DEFAULT N'';
GO

ALTER TABLE [Courses] ADD [Types] int NOT NULL DEFAULT 0;
GO

CREATE TABLE [VideoMaterials] (
    [Id] int NOT NULL IDENTITY,
    [OwnerId] int NOT NULL,
    [Code] nvarchar(40) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    [Source] nvarchar(max) NOT NULL,
    [Hours] decimal(8,2) NOT NULL,
    [Category] nvarchar(max) NOT NULL,
    [Subcategory] nvarchar(max) NOT NULL,
    [Tag] nvarchar(max) NOT NULL,
    [PlaybackScope] nvarchar(max) NOT NULL,
    [RequireWatch] bit NOT NULL,
    [RequireExam] bit NOT NULL,
    [PublicationDate] datetime2 NULL,
    [AvailableFrom] datetime2 NULL,
    [AvailableUntil] datetime2 NULL,
    [ActiveMediaId] uniqueidentifier NULL,
    [DurationSeconds] int NOT NULL,
    CONSTRAINT [PK_VideoMaterials] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [CatalogFiles] (
    [Id] uniqueidentifier NOT NULL,
    [CourseId] int NULL,
    [VideoId] int NULL,
    [Kind] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [ContentType] nvarchar(max) NOT NULL,
    [Content] varbinary(max) NOT NULL,
    [Downloadable] bit NOT NULL,
    CONSTRAINT [PK_CatalogFiles] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CatalogFiles_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CatalogFiles_VideoMaterials_VideoId] FOREIGN KEY ([VideoId]) REFERENCES [VideoMaterials] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [CourseVideos] (
    [CourseId] int NOT NULL,
    [VideoId] int NOT NULL,
    [Order] int NOT NULL,
    CONSTRAINT [PK_CourseVideos] PRIMARY KEY ([CourseId], [VideoId]),
    CONSTRAINT [FK_CourseVideos_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CourseVideos_VideoMaterials_VideoId] FOREIGN KEY ([VideoId]) REFERENCES [VideoMaterials] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_MediaJobs_VideoId] ON [MediaJobs] ([VideoId]);
GO

CREATE UNIQUE INDEX [IX_Courses_Code] ON [Courses] ([Code]) WHERE [Code] IS NOT NULL;
GO

CREATE UNIQUE INDEX [IX_CatalogFiles_CourseId_Kind] ON [CatalogFiles] ([CourseId], [Kind]) WHERE [CourseId] IS NOT NULL;
GO

CREATE UNIQUE INDEX [IX_CatalogFiles_VideoId_Kind] ON [CatalogFiles] ([VideoId], [Kind]) WHERE [VideoId] IS NOT NULL;
GO

CREATE INDEX [IX_CourseVideos_VideoId] ON [CourseVideos] ([VideoId]);
GO

CREATE UNIQUE INDEX [IX_VideoMaterials_Code] ON [VideoMaterials] ([Code]);
GO

ALTER TABLE [MediaJobs] ADD CONSTRAINT [FK_MediaJobs_VideoMaterials_VideoId] FOREIGN KEY ([VideoId]) REFERENCES [VideoMaterials] ([Id]) ON DELETE NO ACTION;
GO

UPDATE Courses SET Code=CONCAT('LEGACY-C',Id), Types=4, Classroom='N' WHERE Code IS NULL;
INSERT INTO VideoMaterials (OwnerId,Code,Name,Description,Source,Hours,Category,Subcategory,Tag,PlaybackScope,RequireWatch,RequireExam,PublicationDate,AvailableFrom,AvailableUntil,ActiveMediaId,DurationSeconds)
SELECT c.OwnerId,CONCAT('LEGACY-V',c.Id),c.Name,c.Description,'',0,c.Category,'','','AssignedCourses',1,0,NULL,NULL,NULL,c.ActiveMediaId,c.DurationSeconds
FROM Courses c WHERE c.OwnerId IS NOT NULL AND EXISTS(SELECT 1 FROM MediaJobs j WHERE j.CourseId=c.Id);
INSERT INTO CourseVideos(CourseId,VideoId,[Order])
SELECT c.Id,v.Id,0 FROM Courses c JOIN VideoMaterials v ON v.Code=CONCAT('LEGACY-V',c.Id);
UPDATE j SET VideoId=v.Id FROM MediaJobs j JOIN VideoMaterials v ON v.Code=CONCAT('LEGACY-V',j.CourseId);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261124081742_SharedVideoCatalog', N'8.0.11');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE [PlaybackGrants] ADD [RelationKey] uniqueidentifier NULL;
GO

ALTER TABLE [CourseVideos] ADD [AccessKey] uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261124082210_CourseVideoGrantGeneration', N'8.0.11');
GO

COMMIT;
GO

