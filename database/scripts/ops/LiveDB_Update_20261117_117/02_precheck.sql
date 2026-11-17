-- 02_precheck READ-ONLY. Console form. Expected RESULT = READY (or ALREADY_APPLIED: skip 03 and run 04_verify).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- Reports what is already on the database before migration 117 (Departments.EditRoomCode).
-- RESULT = READY            run 03.
-- RESULT = ALREADY_APPLIED  117 is already there; 03 would be a harmless no-op; run 04 only.
-- RESULT = STOP_*           do not continue.
-- 117 does not require 116 (it only inserts a permission and Company Admin grants). 116 history is listed for information.
SET NOCOUNT ON;

IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'02_precheck NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END

DECLARE @h117 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql') THEN 1 ELSE 0 END;
DECLARE @p117 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode') THEN 1 ELSE 0 END;
DECLARE @h116 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'116_OrganizationSection.sql') THEN 1 ELSE 0 END;
DECLARE @adminRoles INT = (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin');
DECLARE @adminGrants INT = (
    SELECT COUNT(*)
    FROM [dbo].[RolePermission] rp
    JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
    JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
    WHERE p.[Code] = N'Departments.EditRoomCode' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin');
DECLARE @otherGrants INT = (
    SELECT COUNT(*)
    FROM [dbo].[RolePermission] rp
    JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
    JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
    WHERE p.[Code] = N'Departments.EditRoomCode' AND NOT (r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin'));

DECLARE @backupOk BIT = 0;
BEGIN TRY
    IF EXISTS (
        SELECT 1 FROM msdb.dbo.backupset bs
        JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
        WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1
          AND bs.[has_backup_checksums] = 1 AND bs.[is_damaged] = 0
          AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
          AND bs.[backup_start_date] >= (SELECT d.[create_date] FROM sys.databases d WHERE d.[name] = DB_NAME())
          AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + N'AssetManagementModuleDb[_]pre[_]117[_]%.bak')
        SET @backupOk = 1;
END TRY
BEGIN CATCH
    SET @backupOk = 0;
END CATCH

SELECT [Id], [ScriptName], [AppliedAt], [AppliedBy]
FROM [dbo].[SchemaMigrationHistory]
WHERE [ScriptName] IN (N'116_OrganizationSection.sql', N'117_DepartmentsEditRoomCode.sql')
ORDER BY [Id];

SELECT N'117 history row' AS [check], CASE @h117 WHEN 1 THEN N'present' ELSE N'absent' END AS [state], N'absent (before 03)' AS expected
UNION ALL SELECT N'Departments.EditRoomCode permission', CASE @p117 WHEN 1 THEN N'present' ELSE N'absent' END, N'absent (before 03)'
UNION ALL SELECT N'system Company Admin roles (count, info)', CAST(@adminRoles AS NVARCHAR(20)), N'1 or more'
UNION ALL SELECT N'Company Admin grants of EditRoomCode (count)', CAST(@adminGrants AS NVARCHAR(20)), N'0 before 03; equals Company Admin roles after'
UNION ALL SELECT N'other role grants of EditRoomCode (info; 03 does not add these)', CAST(@otherGrants AS NVARCHAR(20)), N'unchanged by 03'
UNION ALL SELECT N'116 OrganizationSection history (info; not required for 117)', CASE @h116 WHEN 1 THEN N'present' ELSE N'absent' END, N'info only'
UNION ALL SELECT N'COPY_ONLY pre_117 backup in the last 2 hours (01)', CASE @backupOk WHEN 1 THEN N'yes' ELSE N'NO' END, N'yes (run 01 + 01b first)';

SELECT CASE
    WHEN @h117 = 1 AND @p117 = 1 AND @adminRoles >= 1 AND @adminGrants = @adminRoles THEN N'ALREADY_APPLIED'
    WHEN @h117 = 1 OR @p117 = 1 OR @adminGrants >= 1 THEN N'STOP_117_PARTIAL'
    WHEN @backupOk = 0 THEN N'STOP_NO_BACKUP'
    WHEN @adminRoles = 0 THEN N'STOP_NO_COMPANY_ADMIN_ROLE'
    ELSE N'READY' END AS RESULT,
    @adminRoles AS company_admin_roles,
    @adminGrants AS company_admin_grants,
    @otherGrants AS other_role_grants;
