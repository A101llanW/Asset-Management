-- PREPARE ONLY. Do not run without approval.
-- Rollback for 118_AssetTagHistory.sql after redeploying a build without retire/reuse.
-- Restoring parked tags is a data decision: this script drops the history table and permission only.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DELETE rp
FROM [dbo].[RolePermission] rp
INNER JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] = N'Assets.RetireTag';

DELETE FROM [dbo].[Permission] WHERE [Code] = N'Assets.RetireTag';

IF OBJECT_ID(N'dbo.AssetTagHistory', N'U') IS NOT NULL
BEGIN
    DROP TABLE [dbo].[AssetTagHistory];
END

DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'118_AssetTagHistory.sql';

COMMIT TRANSACTION;
GO
