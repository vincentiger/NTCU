BEGIN TRANSACTION;
GO

ALTER TABLE [CourseVideos] ADD [AllChapters] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

CREATE TABLE [CourseVideoChapter] (
    [CourseId] int NOT NULL,
    [VideoId] int NOT NULL,
    [ChapterId] int NOT NULL,
    CONSTRAINT [PK_CourseVideoChapter] PRIMARY KEY ([CourseId], [VideoId], [ChapterId]),
    CONSTRAINT [FK_CourseVideoChapter_CourseChapters_ChapterId] FOREIGN KEY ([ChapterId]) REFERENCES [CourseChapters] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CourseVideoChapter_CourseVideos_CourseId_VideoId] FOREIGN KEY ([CourseId], [VideoId]) REFERENCES [CourseVideos] ([CourseId], [VideoId]) ON DELETE CASCADE
);
GO

CREATE INDEX [IX_CourseVideoChapter_ChapterId] ON [CourseVideoChapter] ([ChapterId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261128083110_CourseVideoChapterAssignments', N'8.0.11');
GO

COMMIT;
GO

