-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 03t_delete_TESTWF_org13_unit_1613  CHANGE (one transaction, XACT_ABORT).  Step 03t of migration 116.
-- Deletes Test-WF (OrganizationId 13) unit 'ZZ-QA3-Grade-1', Id 1613, ONLY if the Id, company and exact name match and
-- NO reference to it remains (child units, assets, any FK or ...DepartmentId column, Bak_ snapshot rows). Only AuditLog
-- history is ignored (old audit rows stay). Otherwise it stops with a clear message and deletes nothing.
-- Refuses without a verified COPY_ONLY pre_116 backup from the last 2 hours (01_backup / 01b_backup_check).
-- One AuditLog row (Migration116.TestWFUnitDelete) keeps the full old row as JSON. Rollback: restore the 01 backup
-- (or re-insert the row from that JSON with IDENTITY_INSERT, by hand).
-- Run before 02c / 03c. Expected RESULT: TESTWF_UNIT_DELETE_OK (or NOT_PRESENT / ALREADY_APPLIED: nothing to do).
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'03t NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
IF NOT EXISTS (
    SELECT 1 FROM msdb.dbo.backupset bs
    JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
    WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1
      AND bs.[is_damaged] = 0 AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
      AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak')
BEGIN
    RAISERROR(N'03t NOT RUN: no verified COPY_ONLY pre_116 backup of this database finished in the last 2 hours. Run 01_backup and 01b_backup_check first.', 16, 1);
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
DECLARE @now DATETIME = GETUTCDATE(), @deleted INT = 0, @oldRow NVARCHAR(MAX);
DECLARE @actor NVARCHAR(256) = LEFT(N'migration116:' + SUSER_SNAME(), 256);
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
IF @state IN (N'NOT_PRESENT', N'ALREADY_APPLIED')
BEGIN
    SELECT @state AS RESULT, @delId AS unit_id, @org AS organization_id, N'nothing to delete in this database' AS note;
    RETURN;
END
IF @state <> N'READY'
BEGIN
    RAISERROR(N'03t NOT RUN (%s): %s', 16, 1, @state, @why);
    RETURN;
END
SET @oldRow = (SELECT * FROM [dbo].[Department] WHERE [Id] = @delId FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES);

BEGIN TRANSACTION;
DELETE FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Name] = @delName;
SET @deleted = @@ROWCOUNT;
IF @deleted <> 1
    THROW 51176, N'03t: the unit was not deleted exactly once (nothing kept).', 1;
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
VALUES (@actor, N'Departments.Delete', N'Department', CAST(@delId AS NVARCHAR(20)), @oldRow, N'Deleted by migration 116 (Test-WF QA unit; Allan 2026-11-16)', @now, @now, 1, @org);
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
VALUES (@actor, N'Migration116.TestWFUnitDelete', N'Department', CAST(@delId AS NVARCHAR(20)), @oldRow, N'Deleted=1', @now, @now, 1, @org);
COMMIT TRANSACTION;

SELECT N'TESTWF_UNIT_DELETE_OK' AS RESULT, @delId AS unit_id, @org AS organization_id, @delName AS unit_name, @deleted AS units_deleted,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [EntityType] = N'Department' AND [EntityId] = CAST(@delId AS NVARCHAR(20))) AS audit_history_rows_kept;
