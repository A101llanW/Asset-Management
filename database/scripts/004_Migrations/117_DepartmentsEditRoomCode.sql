-- 117: own right to change room and class tag initials (Departments.EditRoomCode).
-- Additive and idempotent: no existing table, column, index or row is changed except
-- inserting Permission Departments.EditRoomCode (if missing) and granting it to every system
-- "Company Admin" role (if missing). Company Admin already bypasses tenant permissions;
-- the grant keeps the Roles matrix truthful and lets other roles be given the right later.
-- 116 is OrganizationSection (already applied on the local DB, held in the sections worktree): 117 is next.
-- This right is not tied to Departments.Edit or Settings.Manage.
-- Rollback (only after redeploying a build without this feature):
--   DELETE rp FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId] WHERE p.[Code] = N'Departments.EditRoomCode';
--   DELETE FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode';
--   DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql';
SET NOCOUNT ON;
SET XACT_ABORT ON;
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

SELECT
    (SELECT COUNT(*) FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode') AS PermissionRows,
    (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin') AS CompanyAdminRoles,
    (SELECT COUNT(*) FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
        JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
     WHERE p.[Code] = N'Departments.EditRoomCode' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin') AS CompanyAdminGrants,
    (SELECT COUNT(*) FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
        JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
     WHERE p.[Code] = N'Departments.EditRoomCode' AND NOT (r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin')) AS OtherRoleGrants,
    (SELECT COUNT(*) FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'117_DepartmentsEditRoomCode.sql') AS HistoryRows;
GO
