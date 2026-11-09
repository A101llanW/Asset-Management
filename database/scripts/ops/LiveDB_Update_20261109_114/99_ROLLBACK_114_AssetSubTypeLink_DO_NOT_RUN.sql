-- 114 ROLLBACK - PREPARED, DO NOT RUN. Not part of the migration set; the migration runner never picks this folder up.
-- Purpose: undo 114_AssetSubTypeLink.sql. Safe in either build order: the app checks that the link tables exist before
--   using them (the Linked items screen then says "not available" and reports / search / the grouped list behave as
--   before 114). Still, prefer redeploying the previous build first.
-- Effect: every linked item (AssetSubTypeLinkGroup / AssetSubTypeLinkMember rows) is LOST, the Catalog.LinkItems
--   permission and its role grants are removed, and UX_AssetSubType_Id_Type is dropped. No asset, sub-type, type or
--   category row is touched. AuditLog rows stay. Take a COPY_ONLY backup first.
-- To run on purpose: sqlcmd -E -S <server> -i this_file.sql -v DbName="<database>" ConfirmRollback="YES"
:on error exit
-- DbName and ConfirmRollback are NOT :setvar'd on purpose (a :setvar would override -v). If either is missing sqlcmd stops
-- with "scripting variable not defined". SSMS (SQLCMD Mode): add  :setvar DbName "..."  and  :setvar ConfirmRollback "YES"  above.
IF N'$(ConfirmRollback)' <> N'YES'
BEGIN
    RAISERROR (N'114 rollback NOT run: ConfirmRollback is not YES. This script is DO NOT RUN unless you mean it.', 16, 1);
    SET NOEXEC ON;
END
GO
USE [$(DbName)];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
-- Guard repeated INSIDE the drop batch (see 110 rollback): unsubstituted variables stay literal "$(...)".
IF LEFT(N'$(DbName)', 2) = N'$' + N'(' OR LEFT(N'$(ConfirmRollback)', 2) = N'$' + N'('
BEGIN
    RAISERROR (N'114 rollback NOT run: sqlcmd variables DbName / ConfirmRollback were not substituted (use sqlcmd -v or SSMS SQLCMD Mode).', 16, 1);
    RETURN;
END
IF N'$(ConfirmRollback)' <> N'YES' OR DB_NAME() <> N'$(DbName)'
BEGIN
    RAISERROR (N'114 rollback NOT run: ConfirmRollback is not YES or the current database is not $(DbName).', 16, 1);
    RETURN;
END
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.AssetSubTypeLinkMember', N'U') IS NOT NULL
    DROP TABLE [dbo].[AssetSubTypeLinkMember];
IF OBJECT_ID(N'dbo.AssetSubTypeLinkGroup', N'U') IS NOT NULL
    DROP TABLE [dbo].[AssetSubTypeLinkGroup];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubType') AND [name] = N'UX_AssetSubType_Id_Type')
    DROP INDEX [UX_AssetSubType_Id_Type] ON [dbo].[AssetSubType];
DELETE rp FROM [dbo].[RolePermission] rp
INNER JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] = N'Catalog.LinkItems';
DELETE FROM [dbo].[Permission] WHERE [Code] = N'Catalog.LinkItems';
DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'114_AssetSubTypeLink.sql';
COMMIT TRANSACTION;
PRINT N'114 rollback done.';
GO
SET NOEXEC OFF;
