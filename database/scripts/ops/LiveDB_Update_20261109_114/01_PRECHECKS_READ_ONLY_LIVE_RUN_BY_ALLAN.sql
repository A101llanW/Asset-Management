-- 01  Pre-checks.  READ-ONLY (only SELECTs).  LIVE_RUN_BY_ALLAN.
-- Reports what is already on the database before migration 114 (linked items).
-- Expected on live: 114 absent, neither link table present, no Catalog.LinkItems permission, sub-type Ids unique.
-- RESULT = READY            run 02.
-- RESULT = ALREADY_APPLIED  114 is already there; 02 would be a harmless no-op; run 09 only.
-- RESULT = STOP_*           do not continue; see README "If something fails".
SET NOCOUNT ON;

SELECT DB_NAME() AS [database], @@SERVERNAME AS [server], SYSUTCDATETIME() AS checked_utc;

SELECT [Id], [ScriptName], [AppliedAt], [AppliedBy]
FROM [dbo].[SchemaMigrationHistory]
WHERE [ScriptName] LIKE N'11[0-9][_]%'
ORDER BY [Id];

DECLARE @h114 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'114_AssetSubTypeLink.sql') THEN 1 ELSE 0 END;
DECLARE @t114 INT = CASE WHEN OBJECT_ID(N'dbo.AssetSubTypeLinkGroup', N'U') IS NOT NULL THEN 1 ELSE 0 END
                  + CASE WHEN OBJECT_ID(N'dbo.AssetSubTypeLinkMember', N'U') IS NOT NULL THEN 1 ELSE 0 END;
DECLARE @p114 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Catalog.LinkItems') THEN 1 ELSE 0 END;
DECLARE @base INT = CASE WHEN OBJECT_ID(N'dbo.AssetSubType', N'U') IS NOT NULL THEN 1 ELSE 0 END
                  + CASE WHEN OBJECT_ID(N'dbo.AssetType', N'U') IS NOT NULL THEN 1 ELSE 0 END
                  + CASE WHEN OBJECT_ID(N'dbo.Organization', N'U') IS NOT NULL THEN 1 ELSE 0 END
                  + CASE WHEN OBJECT_ID(N'dbo.Permission', N'U') IS NOT NULL THEN 1 ELSE 0 END
                  + CASE WHEN OBJECT_ID(N'dbo.RolePermission', N'U') IS NOT NULL THEN 1 ELSE 0 END;
DECLARE @admins INT = (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin');

DECLARE @backupOk BIT = 0;
BEGIN TRY
    IF EXISTS (SELECT 1 FROM msdb.dbo.backupset b
               WHERE b.[database_name] = DB_NAME() AND b.[type] = 'D' AND b.[is_copy_only] = 1
                 AND b.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE()))
        SET @backupOk = 1;
END TRY
BEGIN CATCH
    SET @backupOk = 0;
END CATCH

SELECT N'Base tables (AssetSubType, AssetType, Organization, Permission, RolePermission; of 5)' AS [check], CONVERT(NVARCHAR(10), @base) AS [state], N'5' AS expected
UNION ALL SELECT N'114 history row / link tables (of 2) / Catalog.LinkItems', CASE @h114 WHEN 1 THEN N'present' ELSE N'absent' END + N' / ' + CONVERT(NVARCHAR(10), @t114) + N' / ' + CASE @p114 WHEN 1 THEN N'present' ELSE N'absent' END, N'absent / 0 / absent'
UNION ALL SELECT N'System Company Admin roles (get Catalog.LinkItems)', CONVERT(NVARCHAR(10), @admins), N'info only (>= 1)'
UNION ALL SELECT N'COPY_ONLY full backup in the last 2 hours (00)', CASE @backupOk WHEN 1 THEN N'yes' ELSE N'NO' END, N'yes (run 00 first)'
UNION ALL SELECT N'AssetSubType rows (info: none are changed by 114)', CONVERT(NVARCHAR(20), (SELECT COUNT_BIG(*) FROM [dbo].[AssetSubType])), N'info only';

SELECT CASE
    WHEN @base < 5 THEN N'STOP_BASE_TABLES_MISSING'
    WHEN @h114 = 1 AND @t114 = 2 AND @p114 = 1 THEN N'ALREADY_APPLIED'
    WHEN @h114 = 1 OR @t114 > 0 THEN N'STOP_114_PARTIAL'
    WHEN @backupOk = 0 THEN N'STOP_NO_BACKUP'
    ELSE N'READY' END AS [RESULT];
