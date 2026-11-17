-- 03_117_DepartmentsEditRoomCode  CHANGE (one transaction). Idempotent. Expected RESULT = 117_OK (also on a re-run after a full apply).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- Source: database/scripts/004_Migrations/117_DepartmentsEditRoomCode.sql (same statements), plus the backup guard.
-- Guard: right database AND a COPY_ONLY full pre_117 backup of THIS database (script 01) finished in the last 2 hours
-- (msdb.dbo.backupset, checksum, file name AssetManagementModuleDb_pre_117_*.bak, taken after the database was created/restored).
-- Additive and idempotent: inserts Permission Departments.EditRoomCode (if missing) and grants it to every system
-- "Company Admin" role (if missing). Does not change existing tables, columns, indexes, asset tags, or other role grants.
-- Company Admin already bypasses tenant permissions; the grant keeps the Roles matrix truthful.
-- This right is not tied to Departments.Edit or Settings.Manage. Not granted to Platform Admin.
-- 116 is OrganizationSection (separate kit). 117 does not require 116.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @guardMsg NVARCHAR(2000) = NULL;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
    SET @guardMsg = N'03 NOT RUN: connect to the AssetManagementModuleDb database first (current database: ' + DB_NAME() + N').';
ELSE
BEGIN
    BEGIN TRY
        IF NOT EXISTS (
            SELECT 1 FROM msdb.dbo.backupset bs
            JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
            WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1
              AND bs.[has_backup_checksums] = 1 AND bs.[is_damaged] = 0
              AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
              AND bs.[backup_start_date] >= (SELECT d.[create_date] FROM sys.databases d WHERE d.[name] = DB_NAME())
              AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + N'AssetManagementModuleDb[_]pre[_]117[_]%.bak')
            SET @guardMsg = N'03 NOT RUN: no verified COPY_ONLY pre_117 backup of this database finished in the last 2 hours. Run 01_backup and 01b_backup_check first.';
    END TRY
    BEGIN CATCH
        SET @guardMsg = N'03 NOT RUN: cannot read msdb.dbo.backupset to confirm the 01 backup: ' + ERROR_MESSAGE();
    END CATCH
END
IF @guardMsg IS NOT NULL
BEGIN
    RAISERROR(N'%s', 16, 1, @guardMsg);
    RETURN;
END

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETUTCDATE();
IF NOT EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode')
BEGIN
    INSERT INTO [dbo].[Permission] ([Name],[Code],[Module],[Description],[CreatedAt],[IsActive])
    VALUES (N'Edit room and class codes', N'Departments.EditRoomCode', N'Departments',
            N'Change a room or class tag initials (the code used for new asset tags). Existing tags are not rewritten. Can be granted to any role on the Roles page.',
            @now, 1);
END

DECLARE @perm INT = (SELECT TOP 1 [Id] FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode' ORDER BY [Id]);

INSERT INTO [dbo].[RolePermission] ([RoleId], [PermissionId], [OrganizationId])
SELECT r.[Id], @perm, r.[OrganizationId]
FROM [dbo].[Roles] r
WHERE r.[IsSystemRole] = 1
  AND r.[Name] = N'Company Admin'
  AND NOT EXISTS (SELECT 1 FROM [dbo].[RolePermission] rp WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = @perm);

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'117_DepartmentsEditRoomCode.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;

SELECT N'117_OK' AS RESULT,
    DB_NAME() AS [database],
    GETDATE() AS finished_server_time,
    (SELECT COUNT(*) FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode') AS PermissionRows,
    (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin') AS CompanyAdminRoles,
    (SELECT COUNT(*) FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
        JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
     WHERE p.[Code] = N'Departments.EditRoomCode' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin') AS CompanyAdminGrants,
    (SELECT COUNT(*) FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
        JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
     WHERE p.[Code] = N'Departments.EditRoomCode' AND NOT (r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin')) AS OtherRoleGrants,
    (SELECT COUNT(*) FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql') AS HistoryRows;
