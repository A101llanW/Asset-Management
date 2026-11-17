-- 04_verify READ-ONLY. Expected RESULT = ALL_PASS.
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- After 03: Permission Departments.EditRoomCode present and active in module Departments,
-- granted to every system Company Admin role, history row present, Platform Admin not granted by 03.
SET NOCOUNT ON;

IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'04_verify NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END

SELECT [Id], [Name], [Code], [Module], [IsActive]
FROM [dbo].[Permission]
WHERE [Code] = N'Departments.EditRoomCode';

SELECT r.[OrganizationId], r.[Id] AS RoleId, r.[Name]
FROM [dbo].[Roles] r
JOIN [dbo].[RolePermission] rp ON rp.[RoleId] = r.[Id]
JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] = N'Departments.EditRoomCode' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin';

SELECT [Id], [ScriptName], [AppliedAt], [AppliedBy]
FROM [dbo].[SchemaMigrationHistory]
WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql';

DECLARE @permOk BIT = CASE WHEN EXISTS (
    SELECT 1 FROM [dbo].[Permission]
    WHERE [Code] = N'Departments.EditRoomCode' AND [Module] = N'Departments' AND [IsActive] = 1
      AND [Name] = N'Edit room and class codes') THEN 1 ELSE 0 END;
DECLARE @adminRoles INT = (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin');
DECLARE @adminGrants INT = (
    SELECT COUNT(*)
    FROM [dbo].[RolePermission] rp
    JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
    JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
    WHERE p.[Code] = N'Departments.EditRoomCode' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin');
DECLARE @platformGrants INT = (
    SELECT COUNT(*)
    FROM [dbo].[RolePermission] rp
    JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
    JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
    WHERE p.[Code] = N'Departments.EditRoomCode' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Platform Admin');
DECLARE @historyOk BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql') THEN 1 ELSE 0 END;

SELECT CASE
    WHEN @permOk = 1 AND @adminRoles >= 1 AND @adminGrants = @adminRoles AND @platformGrants = 0 AND @historyOk = 1
    THEN N'ALL_PASS' ELSE N'SOME_FAIL' END AS RESULT,
    @permOk AS permission_ok,
    @adminRoles AS company_admin_roles,
    @adminGrants AS company_admin_grants,
    @platformGrants AS platform_admin_grants,
    @historyOk AS history_ok;
