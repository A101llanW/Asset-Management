-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 02t_precheck_TESTWF_org13_unit_1613  READ-ONLY.  Step 03t of migration 116.
-- Unit to delete: Test-WF (OrganizationId 13) 'ZZ-QA3-Grade-1', Id 1613 (local id; Allan 2026-11-16 12:59 EAT "DELETE it").
-- Counts every reference to it (all foreign keys to Department plus the non-FK int ...DepartmentId columns, child units
-- through ParentDepartmentId, assets, Bak_ snapshot tables). Only AuditLog history is ignored (kept as history).
-- Expected RESULT: READY (03t will delete it), or NOT_PRESENT / ALREADY_APPLIED (nothing to do in this database).
-- FAIL = stop: a mismatch (id / company / name differ) or references remain (listed); fix by hand first.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'02t_precheck NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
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
IF NOT EXISTS (SELECT 1 FROM [dbo].[Organization] WHERE [Id] = @org AND [Name] = @orgName)
BEGIN
    SET @state = N'MISMATCH'; SET @why = N'Organization ' + CAST(@org AS NVARCHAR(10)) + N' is not ' + @orgName;
END
SELECT TOP 1 @otherId = [Id] FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Name] = @delName AND [Id] <> @delId ORDER BY [Id];
IF @state IS NULL AND @otherId IS NOT NULL
BEGIN
    SET @state = N'MISMATCH';
    SET @why = N'company ' + CAST(@org AS NVARCHAR(10)) + N' has a unit named ' + @delName + N' with id ' + CAST(@otherId AS NVARCHAR(10)) + N' (expected only id ' + CAST(@delId AS NVARCHAR(10)) + N'); update the kit ids first';
END
IF @state IS NULL AND NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId)
BEGIN
    SET @state = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.TestWFUnitDelete' AND [EntityId] = CAST(@delId AS NVARCHAR(20)))
                      THEN N'ALREADY_APPLIED' ELSE N'NOT_PRESENT' END;
END
IF @state IS NULL AND NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Name] = @delName)
BEGIN
    SET @state = N'MISMATCH';
    SELECT @why = N'unit id ' + CAST(@delId AS NVARCHAR(10)) + N' is ' + ISNULL([Name], N'?') + N' in company ' + ISNULL(CAST([OrganizationId] AS NVARCHAR(10)), N'none')
        + N', not ' + @delName + N' in company ' + CAST(@org AS NVARCHAR(10)) + N'; nothing deleted'
    FROM [dbo].[Department] WHERE [Id] = @delId;
END
IF @state IS NULL
BEGIN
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
    SET @refList = LEFT((SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ') WITHIN GROUP (ORDER BY [ColumnRef])
        FROM @refCounts WHERE [Rows] > 0), 2000);
    IF @refList IS NOT NULL
    BEGIN
        SET @state = N'HAS_REFERENCES';
        SET @why = N'unit ' + CAST(@delId AS NVARCHAR(10)) + N' ' + @delName + N' is still referenced (only AuditLog history is ignored; Bak_ rows count for this unit): ' + @refList;
    END
    ELSE SET @state = N'READY';
END
SELECT CASE WHEN @state IN (N'READY', N'NOT_PRESENT', N'ALREADY_APPLIED') THEN @state ELSE N'FAIL' END AS RESULT,
    @state AS state, @why AS problems, @delId AS unit_id, @org AS organization_id,
    (SELECT TOP 1 [Name] + N' (' + ISNULL([Code], N'') + N', kind ' + CAST([DepartmentKind] AS NVARCHAR(5)) + N', active ' + CAST(CAST([IsActive] AS INT) AS NVARCHAR(5)) + N')'
     FROM [dbo].[Department] WHERE [Id] = @delId) AS unit_now,
    (SELECT COUNT(*) FROM [dbo].[Department] WHERE [ParentDepartmentId] = @delId) AS child_units,
    (SELECT COUNT(*) FROM [dbo].[Asset] WHERE [DepartmentId] = @delId) AS assets_on_unit,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [EntityType] = N'Department' AND [EntityId] = CAST(@delId AS NVARCHAR(20))) AS audit_history_rows_kept;
