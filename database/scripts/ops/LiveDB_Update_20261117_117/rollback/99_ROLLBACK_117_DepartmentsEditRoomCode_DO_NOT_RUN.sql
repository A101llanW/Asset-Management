-- 99_ROLLBACK_117  DO NOT RUN unless rolling back 117 after the previous build is back in place.
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- Preferred rollback is to restore the pre_117 COPY_ONLY backup with the site stopped
-- (that also undoes everything done after the backup).
-- This script only removes Departments.EditRoomCode grants, the permission row, and the 117 history row.
-- It does not touch 116, asset tags, or other permissions.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'99_ROLLBACK NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END

BEGIN TRANSACTION;

DELETE rp
FROM [dbo].[RolePermission] rp
JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] = N'Departments.EditRoomCode';

DELETE FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode';

DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql';

COMMIT TRANSACTION;

SELECT N'117_ROLLED_BACK' AS RESULT,
    (SELECT COUNT(*) FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode') AS PermissionRows,
    (SELECT COUNT(*) FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql') AS HistoryRows;
