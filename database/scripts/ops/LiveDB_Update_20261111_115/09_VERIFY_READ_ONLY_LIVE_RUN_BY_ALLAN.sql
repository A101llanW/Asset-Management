-- 09  Verify after 02.  READ-ONLY (only SELECTs).  LIVE_RUN_BY_ALLAN.
-- Expected: ApprovalReminderSentLog present with unique period index, Reports.LabelPrints granted to Company Admin, history row, RESULT = OK.
SET NOCOUNT ON;

SELECT OBJECT_NAME(i.[object_id]) AS [table], i.[name] AS [index_name], i.[is_unique]
FROM sys.indexes i
WHERE i.[object_id] = OBJECT_ID(N'dbo.ApprovalReminderSentLog') AND i.[name] IS NOT NULL
ORDER BY i.[name];

SELECT [Id], [Name], [Code], [Module], [IsActive] FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints';

SELECT r.[OrganizationId], r.[Id] AS RoleId, r.[Name]
FROM [dbo].[Roles] r
JOIN [dbo].[RolePermission] rp ON rp.[RoleId] = r.[Id]
JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] = N'Reports.LabelPrints' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin';

SELECT [Id], [ScriptName], [AppliedAt], [AppliedBy]
FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql';

SELECT CASE
    WHEN OBJECT_ID(N'dbo.ApprovalReminderSentLog', N'U') IS NOT NULL
     AND EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.ApprovalReminderSentLog') AND [name] = N'UX_ApprovalReminderSentLog_Period' AND [is_unique] = 1)
     AND EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints')
     AND EXISTS (
            SELECT 1 FROM [dbo].[Roles] r
            JOIN [dbo].[RolePermission] rp ON rp.[RoleId] = r.[Id]
            JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
            WHERE p.[Code] = N'Reports.LabelPrints' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin')
     AND EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql')
    THEN N'OK' ELSE N'NOT_OK' END AS [RESULT];