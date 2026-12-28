-- 118: retire and reuse tags. Adds AssetTagHistory and permission Assets.RetireTag.
-- Additive and idempotent. Parks no existing tags. Company Admin grant only.
-- Rollback: 118_Rollback_AssetTagHistory_PREPARE_DO_NOT_RUN.sql (do not run without approval).
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.AssetTagHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AssetTagHistory]
    (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AssetTagHistory] PRIMARY KEY CLUSTERED,
        [OrganizationId] INT NOT NULL,
        [AssetId] INT NOT NULL CONSTRAINT [FK_AssetTagHistory_Asset] REFERENCES [dbo].[Asset]([Id]),
        [OriginalTag] NVARCHAR(60) NOT NULL,
        [ParkedTag] NVARCHAR(60) NOT NULL,
        [ReasonCode] NVARCHAR(40) NOT NULL,
        [ReasonNote] NVARCHAR(300) NULL,
        [ActorUserId] NVARCHAR(128) NULL,
        [ActorName] NVARCHAR(200) NULL,
        [OccurredAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_AssetTagHistory_OccurredAt] DEFAULT (SYSUTCDATETIME()),
        [EventType] NVARCHAR(20) NOT NULL,
        [ReusedByAssetId] INT NULL
    );
    CREATE NONCLUSTERED INDEX [IX_AssetTagHistory_Org_Original] ON [dbo].[AssetTagHistory] ([OrganizationId], [OriginalTag], [Id] DESC);
    CREATE NONCLUSTERED INDEX [IX_AssetTagHistory_Org_Asset] ON [dbo].[AssetTagHistory] ([OrganizationId], [AssetId], [Id] DESC);
    CREATE NONCLUSTERED INDEX [IX_AssetTagHistory_ReusedBy] ON [dbo].[AssetTagHistory] ([ReusedByAssetId]) WHERE [ReusedByAssetId] IS NOT NULL;
END

DECLARE @now DATETIME = GETUTCDATE();
IF NOT EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Assets.RetireTag')
BEGIN
    INSERT INTO [dbo].[Permission] ([Name],[Code],[Module],[Description],[CreatedAt],[IsActive])
    VALUES (N'Retire asset tag', N'Assets.RetireTag', N'Assets',
            N'Retire an asset and free its current tag so the tag can be typed onto another asset. Company Admin by default; can be granted on the Roles page.',
            @now, 1);
END

DECLARE @perm INT = (SELECT TOP 1 [Id] FROM [dbo].[Permission] WHERE [Code] = N'Assets.RetireTag' ORDER BY [Id]);

INSERT INTO [dbo].[RolePermission] ([RoleId], [PermissionId], [OrganizationId])
SELECT r.[Id], @perm, r.[OrganizationId]
FROM [dbo].[Roles] r
WHERE r.[IsSystemRole] = 1
  AND r.[Name] = N'Company Admin'
  AND NOT EXISTS (SELECT 1 FROM [dbo].[RolePermission] rp WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = @perm);

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'118_AssetTagHistory.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'118_AssetTagHistory.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM sys.tables WHERE name = N'AssetTagHistory') AS HistoryTable,
    (SELECT COUNT(*) FROM [dbo].[Permission] WHERE [Code] = N'Assets.RetireTag') AS PermissionRows,
    (SELECT COUNT(*) FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'118_AssetTagHistory.sql') AS HistoryRows;
GO
