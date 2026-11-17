# Shared SQL snippets for the 116 company-sections kit (generated; do not hand-edit the .sql outputs).
import re

HDR = """-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
"""

DBGUARD = """IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'{STEP} NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
"""

BACKUPGUARD = """IF NOT EXISTS (
    SELECT 1 FROM msdb.dbo.backupset bs
    JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
    WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1
      AND bs.[is_damaged] = 0 AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
      AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak')
BEGIN
    RAISERROR(N'{STEP} NOT RUN: no verified COPY_ONLY pre_116 backup of this database finished in the last 2 hours. Run 01_backup and 01b_backup_check first.', 16, 1);
    RETURN;
END
"""

# @snap: assets, tags (whole database and this company), printed-label history, open requisitions.
SNAPSHOT = """SELECT @{V} = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @{V} = @{V} + N';OrgAssets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';OrgTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[Asset] WHERE [OrganizationId] = @org;
SELECT @{V} = @{V} + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @{V} = @{V} + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @{V} = @{V} + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
"""

# Every column that can hold a Department id: all foreign keys to Department(Id) plus the non-FK int
# "...DepartmentId" columns (AssetCustodyEvent From/To, AssetTagRenameBatch.ScopeDepartmentId,
# PurchaseRequest.TargetDepartmentId, Users.DepartmentId, ...).
# Allan 2026-11-16: only AUDIT HISTORY is ignored. AuditLog stores the unit as text (EntityId NVARCHAR), so it never
# appears here and its old rows that point at the deleted unit are kept as history. Every other reference counts,
# including the Bak_* snapshot tables: those are listed with Snapshot = 1 and are NEVER repointed (they are frozen
# copies). Allan 2026-11-16 12:59 EAT: Bak_ rows that point at the unit being deleted (NIS 1614) may be cleared, so
# 03b clears them inside its transaction (nullable column -> NULL, NOT NULL column -> only those rows deleted; counts per
# table logged) and 02 only REPORTS them. Any other reference left after the repoint still THROWs (nothing deleted).
REFCOLS = """INSERT INTO @refCols ([SchemaName], [TableName], [ColumnName], [Snapshot], [Nullable])
SELECT DISTINCT s.[name], t.[name], c.[name], CASE WHEN t.[name] LIKE N'Bak[_]%' THEN 1 ELSE 0 END, c.[is_nullable]
FROM sys.columns c
JOIN sys.tables t ON t.[object_id] = c.[object_id]
JOIN sys.schemas s ON s.[schema_id] = t.[schema_id]
WHERE t.[is_ms_shipped] = 0 AND t.[name] <> N'AuditLog' AND c.[system_type_id] = 56
  AND (c.[name] LIKE N'%DepartmentId'
       OR EXISTS (SELECT 1 FROM sys.foreign_key_columns fc
                  WHERE fc.[parent_object_id] = c.[object_id] AND fc.[parent_column_id] = c.[column_id]
                    AND fc.[referenced_object_id] = OBJECT_ID(N'dbo.Department')));
"""

COUNTREFS = """DELETE FROM @refCounts;
SELECT @refSql = STRING_AGG(CAST(N'SELECT N''' + [TableName] + N'.' + [ColumnName] + N''', COUNT(*) FROM '
    + QUOTENAME([SchemaName]) + N'.' + QUOTENAME([TableName]) + N' WHERE ' + QUOTENAME([ColumnName]) + N' = @id' AS NVARCHAR(MAX)), N' UNION ALL ')
FROM @refCols;
IF @refSql IS NOT NULL AND @{ID} IS NOT NULL
    INSERT INTO @refCounts ([ColumnRef], [Rows]) EXEC sp_executesql @refSql, N'@id INT', @id = @{ID};
"""

# Allan 2026-11-16 13:53 EAT ("IGNORE"): Test-WF (org 13) QA unit 1613 'ZZ-QA3-Grade-1' and its 3 child classes are left
# completely untouched by every 116 step (names, descriptions, sections, parents, assets, Bak_ rows). Matched by Id AND
# company AND exact current name, so nothing else is excluded (on a database where they differ, nothing is excluded).
KEEP_UNITS = [(1611, 13, 'ZZ-QA3-Class-1S'), (1613, 13, 'ZZ-QA3-Grade-1'), (1614, 13, 'ZZ-QA3-Class-1Q'), (1615, 13, 'ZZ-QA3-Class-1R')]
KEEP = """DECLARE @keep TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [Name] NVARCHAR(400) NOT NULL);
INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES """ + ', '.join("(%d, %d, N'%s')" % k for k in KEEP_UNITS) + """;
"""

def not_kept(alias):
    # SQL predicate: the unit (alias) is NOT one of the kept units (exact Id + company + name).
    return ("NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = " + alias + ".[Id] AND k.[OrganizationId] = " + alias
            + ".[OrganizationId] AND k.[Name] = " + alias + ".[Name])")

def check_console(name, sql):
    bad = []
    for i, line in enumerate(sql.split('\n'), 1):
        if re.search(r'<[A-Za-z]', line) or '&#' in line:
            bad.append('%s:%d: %s' % (name, i, line.strip()))
        if re.match(r'^\s*GO\s*$', line, re.I):
            bad.append('%s:%d: GO' % (name, i))
    if bad:
        raise SystemExit('CONSOLE RULE VIOLATION\n' + '\n'.join(bad))
