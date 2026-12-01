BEGIN TRANSACTION;
GO

DROP INDEX [IX_Courses_Code] ON [Courses];
GO

CREATE UNIQUE INDEX [IX_Courses_Code] ON [Courses] ([Code]) WHERE [Code] IS NOT NULL AND [Archived] = 0;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261128144529_ReuseArchivedCourseCodes', N'8.0.11');
GO

COMMIT;
GO

