-- 09  Verify 113 (READ ONLY).  LIVE_RUN_BY_ALLAN.  Expected last line: RESULT = OK.
SET NOCOUNT ON;
DECLARE @nullable BIT = (SELECT c.[is_nullable] FROM sys.columns c WHERE c.[object_id] = OBJECT_ID(N'dbo.SystemSetting') AND c.[name] = N'OrganizationId');
DECLARE @ix INT = (SELECT COUNT(*) FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'IX_SystemSetting_OrganizationId');
DECLARE @fk INT = (SELECT COUNT(*) FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'FK_SystemSetting_Organization' AND [is_not_trusted] = 0);
DECLARE @hist INT = (SELECT COUNT(*) FROM dbo.SchemaMigrationHistory WHERE [ScriptName] = N'113_SystemSettingPlatformNull.sql');
SELECT @nullable AS organizationid_nullable, @ix AS index_present, @fk AS fk_present_trusted, @hist AS history_rows,
       (SELECT COUNT(*) FROM dbo.SystemSetting) AS systemsetting_rows,
       (SELECT COUNT(*) FROM dbo.SystemSetting WHERE [OrganizationId] IS NULL) AS platform_rows;
SELECT CASE WHEN @nullable = 1 AND @ix = 1 AND @fk = 1 AND @hist >= 1 THEN N'OK' ELSE N'NOT_OK' END AS RESULT;
