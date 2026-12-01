BEGIN TRANSACTION;
GO

ALTER TABLE [Members] ADD [AdminApprovalStatus] nvarchar(20) NULL;
GO

ALTER TABLE [Members] ADD [AdminApprovedRole] nvarchar(40) NULL;
GO

ALTER TABLE [Members] ADD [AdminReviewNote] nvarchar(500) NULL;
GO

ALTER TABLE [Members] ADD [AdminReviewedBy] int NULL;
GO

ALTER TABLE [Members] ADD [AdminReviewedUtc] datetime2 NULL;
GO

ALTER TABLE [Members] ADD [LoginName] nvarchar(80) NULL;
GO

CREATE UNIQUE INDEX [IX_Members_LoginName] ON [Members] ([LoginName]) WHERE [LoginName] IS NOT NULL;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261124065236_AdminRegistrationApproval', N'8.0.11');
GO

COMMIT;
GO

