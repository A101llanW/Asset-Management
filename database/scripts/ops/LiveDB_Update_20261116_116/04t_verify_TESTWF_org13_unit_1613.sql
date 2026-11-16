-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 04t_verify_TESTWF_org13_unit_1613  READ-ONLY.  Step 03t of migration 116.
-- Expected RESULT: ALL_PASS: unit 1613 'ZZ-QA3-Grade-1' is gone from Test-WF (or was never in this database), no unit of
-- company 13 has that name, and no reference to id 1613 is left (FKs, ...DepartmentId columns, Bak_ tables;
-- AuditLog history is kept on purpose).
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'04t_verify NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
DECLARE @org INT = 13;
DECLARE @orgName NVARCHAR(400) = N'Test-WF';
DECLARE @delId INT = 1613;
DECLARE @delName NVARCHAR(400) = N'ZZ-QA3-Grade-1';
DECLARE @refCols TABLE ([SchemaName] SYSNAME, [TableName] SYSNAME, [ColumnName] SYSNAME, [Snapshot] BIT NOT NULL, [Nullable] BIT NOT NULL);
DECLARE @refCounts TABLE ([ColumnRef] NVARCHAR(300), [Rows] INT);
DECLARE @refSql NVARCHAR(MAX);
DECLARE @state NVARCHAR(40) = NULL, @why NVARCHAR(2000) = NULL, @refList NVARCHAR(2000) = NULL, @otherId INT = NULL;
DECLARE @fail TABLE ([Check] NVARCHAR(600));
INSERT INTO @refCols ([SchemaName], [TableName], [ColumnName], [Snapshot], [Nullable])
SELECT DISTINCT s.[name], t.[name], c.[name], CASE WHEN t.[name] LIKE N'Bak[_]%' THEN 1 ELSE 0 END, c.[is_nullable]
FROM sys.columns c
JOIN sys.tables t ON t.[object_id] = c.[object_id]
JOIN sys.schemas s ON s.[schema_id] = t.[schema_id]
WHERE t.[is_ms_shipped] = 0 AND t.[name] <> N'AuditLog' AND c.[system_type_id] = 56
  AND (c.[name] LIKE N'%DepartmentId'
       OR EXISTS (SELECT 1 FROM sys.foreign_key_columns fc
                  WHERE fc.[parent_object_id] = c.[object_id] AND fc.[parent_column_id] = c.[column_id]
                    AND fc.[referenced_object_id] = OBJECT_ID(N'dbo.Department')));
DELETE FROM @refCounts;
SELECT @refSql = STRING_AGG(CAST(N'SELECT N''' + [TableName] + N'.' + [ColumnName] + N''', COUNT(*) FROM '
    + QUOTENAME([SchemaName]) + N'.' + QUOTENAME([TableName]) + N' WHERE ' + QUOTENAME([ColumnName]) + N' = @id' AS NVARCHAR(MAX)), N' UNION ALL ')
FROM @refCols;
IF @refSql IS NOT NULL AND @delId IS NOT NULL
    INSERT INTO @refCounts ([ColumnRef], [Rows]) EXEC sp_executesql @refSql, N'@id INT', @id = @delId;
IF EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Name] = @delName)
    INSERT INTO @fail VALUES (N'unit ' + CAST(@delId AS NVARCHAR(10)) + N' ' + @delName + N' still exists');
IF EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Name] = @delName)
    INSERT INTO @fail VALUES (N'company ' + CAST(@org AS NVARCHAR(10)) + N' still has a unit named ' + @delName);
IF NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId)
    INSERT INTO @fail SELECT N'reference to deleted unit ' + CAST(@delId AS NVARCHAR(10)) + N': ' + [ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) FROM @refCounts WHERE [Rows] > 0;
SELECT CASE WHEN EXISTS (SELECT 1 FROM @fail) THEN N'FAIL' ELSE N'ALL_PASS' END AS RESULT,
    (SELECT STRING_AGG(CAST([Check] AS NVARCHAR(MAX)), N' | ') FROM @fail) AS failed,
    @delId AS unit_id, @org AS organization_id,
    CASE WHEN EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.TestWFUnitDelete' AND [EntityId] = CAST(@delId AS NVARCHAR(20)))
         THEN N'deleted by 03t' ELSE N'not deleted by 03t (not present here)' END AS how,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [EntityType] = N'Department' AND [EntityId] = CAST(@delId AS NVARCHAR(20))) AS audit_history_rows_kept;
