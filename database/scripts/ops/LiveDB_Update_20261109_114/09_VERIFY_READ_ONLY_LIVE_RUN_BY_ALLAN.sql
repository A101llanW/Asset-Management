-- 09  Verify after 02.  READ-ONLY (only SELECTs).  LIVE_RUN_BY_ALLAN.
-- Expected: both link tables, their 5 FKs and 6 indexes (+ UX_AssetSubType_Id_Type), Catalog.LinkItems granted to every
-- system Company Admin role, the 114 history row, and RESULT = OK.
SET NOCOUNT ON;
SELECT t.[name] AS [table], (SELECT SUM(p.[rows]) FROM sys.partitions p WHERE p.[object_id] = t.[object_id] AND p.[index_id] IN (0, 1)) AS [rows]
FROM sys.tables t WHERE t.[name] IN (N'AssetSubTypeLinkGroup', N'AssetSubTypeLinkMember');

SELECT fk.[name] AS foreign_key, OBJECT_NAME(fk.[parent_object_id]) AS [table], OBJECT_NAME(fk.[referenced_object_id]) AS [references], fk.[is_not_trusted]
FROM sys.foreign_keys fk
WHERE fk.[parent_object_id] IN (OBJECT_ID(N'dbo.AssetSubTypeLinkGroup'), OBJECT_ID(N'dbo.AssetSubTypeLinkMember'))
ORDER BY 2, 1;

SELECT OBJECT_NAME(i.[object_id]) AS [table], i.[name] AS [index], i.[is_unique], i.[has_filter], i.[filter_definition]
FROM sys.indexes i
WHERE i.[name] IN (N'UX_AssetSubType_Id_Type', N'UX_AssetSubTypeLinkGroup_Id_Type_Org', N'UX_AssetSubTypeLinkGroup_Org_ReportName',
                   N'IX_AssetSubTypeLinkGroup_Org_Type', N'UX_AssetSubTypeLinkMember_SubType', N'IX_AssetSubTypeLinkMember_Group')
ORDER BY 1, 2;

DECLARE @perm INT = (SELECT TOP 1 [Id] FROM [dbo].[Permission] WHERE [Code] = N'Catalog.LinkItems' ORDER BY [Id]);
DECLARE @admins INT = (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin');
DECLARE @granted INT = (SELECT COUNT(*) FROM [dbo].[Roles] r WHERE r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin'
                        AND EXISTS (SELECT 1 FROM [dbo].[RolePermission] rp WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = @perm));
SELECT @perm AS catalog_linkitems_permission_id, @admins AS company_admin_roles, @granted AS company_admin_roles_granted;

SELECT [Id], [ScriptName], [AppliedAt], [AppliedBy]
FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'114_AssetSubTypeLink.sql';

SELECT CASE WHEN OBJECT_ID(N'dbo.AssetSubTypeLinkGroup', N'U') IS NOT NULL
             AND OBJECT_ID(N'dbo.AssetSubTypeLinkMember', N'U') IS NOT NULL
             AND (SELECT COUNT(*) FROM sys.foreign_keys WHERE [parent_object_id] IN (OBJECT_ID(N'dbo.AssetSubTypeLinkGroup'), OBJECT_ID(N'dbo.AssetSubTypeLinkMember'))) = 5
             AND (SELECT COUNT(*) FROM sys.indexes WHERE [name] IN (N'UX_AssetSubType_Id_Type', N'UX_AssetSubTypeLinkGroup_Id_Type_Org', N'UX_AssetSubTypeLinkGroup_Org_ReportName',
                   N'IX_AssetSubTypeLinkGroup_Org_Type', N'UX_AssetSubTypeLinkMember_SubType', N'IX_AssetSubTypeLinkMember_Group')) = 6
             AND @perm IS NOT NULL AND @granted = @admins
             AND EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'114_AssetSubTypeLink.sql')
            THEN N'OK' ELSE N'NOT_OK' END AS [RESULT];
