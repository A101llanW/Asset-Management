-- 01  Prechecks for 113 (READ ONLY: SELECTs only).  LIVE_RUN_BY_ALLAN.
-- Shows the SystemSetting.OrganizationId column, the index/FK that 02 drops and re-creates, row counts, and whether 113 is
-- already recorded. Last line = RESULT:
--   READY            OrganizationId is NOT NULL and 113 is not recorded -> run 02.
--   ALREADY_APPLIED  OrganizationId is nullable and 113 is recorded -> skip to 09.
--   STOP_*           do not run 02; send this output to the developer.
SET NOCOUNT ON;
SELECT DB_NAME() AS [database], GETDATE() AS server_time;
SELECT c.[name], c.[is_nullable], TYPE_NAME(c.[user_type_id]) AS [type]
FROM sys.columns c WHERE c.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId';
SELECT i.[name] AS index_name, i.[is_unique], i.[has_filter] FROM sys.indexes i
WHERE i.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND i.[name] IS NOT NULL;
SELECT fk.[name] AS fk_name FROM sys.foreign_keys fk WHERE fk.[parent_object_id] = OBJECT_ID(N'dbo.SystemSetting');
SELECT COUNT(*) AS systemsetting_rows FROM dbo.SystemSetting;
SELECT COUNT(*) AS history_113 FROM dbo.SchemaMigrationHistory WHERE [ScriptName] = N'113_SystemSettingPlatformNull.sql';
-- Other indexes / stats / views that depend on OrganizationId would block the ALTER: list them (expected: only IX_SystemSetting_OrganizationId).
SELECT i.[name] AS dependent_index FROM sys.index_columns ic
JOIN sys.indexes i ON i.[object_id] = ic.[object_id] AND i.[index_id] = ic.[index_id]
JOIN sys.columns c ON c.[object_id] = ic.[object_id] AND c.[column_id] = ic.[column_id]
WHERE ic.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId';
SELECT s.[name] AS user_stats_on_column FROM sys.stats s
JOIN sys.stats_columns sc ON sc.[object_id] = s.[object_id] AND sc.[stats_id] = s.[stats_id]
JOIN sys.columns c ON c.[object_id] = sc.[object_id] AND c.[column_id] = sc.[column_id]
WHERE s.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId' AND s.[user_created] = 1;
SELECT OBJECT_NAME(d.[referencing_id]) AS schemabound_dependent FROM sys.sql_expression_dependencies d
JOIN sys.sql_modules m ON m.[object_id] = d.[referencing_id] AND m.[is_schema_bound] = 1
WHERE d.[referenced_id] = OBJECT_ID(N'dbo.SystemSetting');

DECLARE @nullable BIT = (SELECT c.[is_nullable] FROM sys.columns c WHERE c.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId');
DECLARE @hist INT = (SELECT COUNT(*) FROM dbo.SchemaMigrationHistory WHERE [ScriptName] = N'113_SystemSettingPlatformNull.sql');
DECLARE @otherIdx INT = (SELECT COUNT(*) FROM sys.index_columns ic
    JOIN sys.indexes i ON i.[object_id] = ic.[object_id] AND i.[index_id] = ic.[index_id]
    JOIN sys.columns c ON c.[object_id] = ic.[object_id] AND c.[column_id] = ic.[column_id]
    WHERE ic.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId' AND i.[name] <> N'IX_SystemSetting_OrganizationId');
DECLARE @userStats INT = (SELECT COUNT(*) FROM sys.stats s
    JOIN sys.stats_columns sc ON sc.[object_id] = s.[object_id] AND sc.[stats_id] = s.[stats_id]
    JOIN sys.columns c ON c.[object_id] = sc.[object_id] AND c.[column_id] = sc.[column_id]
    WHERE s.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId' AND s.[user_created] = 1);
DECLARE @bound INT = (SELECT COUNT(*) FROM sys.sql_expression_dependencies d
    JOIN sys.sql_modules m ON m.[object_id] = d.[referencing_id] AND m.[is_schema_bound] = 1
    WHERE d.[referenced_id] = OBJECT_ID(N'dbo.SystemSetting'));
SELECT CASE
    WHEN @nullable IS NULL THEN N'STOP_COLUMN_MISSING'
    WHEN @nullable = 1 AND @hist > 0 THEN N'ALREADY_APPLIED'
    WHEN @nullable = 1 AND @hist = 0 THEN N'STOP_NULLABLE_WITHOUT_HISTORY'
    WHEN @otherIdx > 0 OR @userStats > 0 OR @bound > 0 THEN N'STOP_OTHER_DEPENDENCY_ON_COLUMN'
    ELSE N'READY' END AS RESULT;
