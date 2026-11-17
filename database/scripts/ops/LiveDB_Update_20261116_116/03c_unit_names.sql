-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 03c_unit_names  CHANGE (one transaction, XACT_ABORT).  Step 03c of migration 116 (all companies).
-- Rename rules (all companies, every unit kind; codes unchanged):
--   Name        LIKE 'Grade [0-9]%'   ->  'Year' + the rest      ('Grade 10A' -> 'Year 10A', 'Grade 7 homerooms' -> 'Year 7 homerooms')
--   Description LIKE '%Grade [0-9]%'  ->  every 'Grade ' becomes 'Year ' in that description
-- Never touched (Allan 2026-11-16 13:53 EAT "IGNORE"; matched by Id + company + exact name, @keep):
--   Test-WF (org 13) 1613 'ZZ-QA3-Grade-1' and its classes 1611, 1614, 1615 keep their names and descriptions and are
--   not counted as leftover 'Grade' text in 02c / 04c.
-- Refuses unless a verified COPY_ONLY pre_116 backup finished in the last 2 hours and every 02c check passes again.
-- Writes one AuditLog row per changed name (Migration116.UnitNames.Name) and description (.Description) with the
-- exact old and new text (used by rollback/99c), and one Migration116.UnitNames row per company with its unit
-- count, structure checksum (id, code, parent, kind, active, tag initials) and the whole-database snapshot.
-- THROWs (nothing kept) if assets, tags, print history, open requisitions, unit count or structure changed.
-- Independent of 03a / 03b (touches only Department.Name / Description). Run after 03b.
-- Expected RESULT: UNIT_NAMES_116_OK with counts (or ALREADY_APPLIED).
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'03c NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
IF NOT EXISTS (
    SELECT 1 FROM msdb.dbo.backupset bs
    JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
    WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1
      AND bs.[is_damaged] = 0 AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
      AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak')
BEGIN
    RAISERROR(N'03c NOT RUN: no verified COPY_ONLY pre_116 backup of this database finished in the last 2 hours. Run 01_backup and 01b_backup_check first.', 16, 1);
    RETURN;
END
DECLARE @keep TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [Name] NVARCHAR(400) NOT NULL);
INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES (1611, 13, N'ZZ-QA3-Class-1S'), (1613, 13, N'ZZ-QA3-Grade-1'), (1614, 13, N'ZZ-QA3-Class-1Q'), (1615, 13, N'ZZ-QA3-Class-1R');
DECLARE @rn TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [ParentId] INT NULL,
    [OldName] NVARCHAR(400) NOT NULL, [NewName] NVARCHAR(400) NOT NULL, [OldDesc] NVARCHAR(1000) NULL, [NewDesc] NVARCHAR(1000) NULL,
    [NameChanges] BIT NOT NULL, [DescChanges] BIT NOT NULL);
DECLARE @orgs TABLE ([OrganizationId] INT PRIMARY KEY, [Units] INT NOT NULL, [UnitChecksum] INT NOT NULL);
DECLARE @problems TABLE ([Problem] NVARCHAR(600) NOT NULL);
DECLARE @snapBefore NVARCHAR(4000), @snapAfter NVARCHAR(4000), @now DATETIME = GETUTCDATE();
DECLARE @actor NVARCHAR(256) = LEFT(N'migration116:' + SUSER_SNAME(), 256);
DECLARE @names INT = 0, @descs INT = 0;
IF EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames')
BEGIN
    SELECT N'ALREADY_APPLIED' AS RESULT;
    RETURN;
END
DELETE FROM @rn; DELETE FROM @orgs; DELETE FROM @problems;
INSERT INTO @rn ([Id], [OrganizationId], [ParentId], [OldName], [NewName], [OldDesc], [NewDesc], [NameChanges], [DescChanges])
SELECT d.[Id], d.[OrganizationId], d.[ParentDepartmentId], d.[Name],
    CASE WHEN d.[Name] LIKE N'Grade [0-9]%' THEN N'Year' + SUBSTRING(d.[Name], 6, 400) ELSE d.[Name] END,
    d.[Description],
    CASE WHEN d.[Description] LIKE N'%Grade [0-9]%' THEN REPLACE(d.[Description], N'Grade ', N'Year ') ELSE d.[Description] END,
    CASE WHEN d.[Name] LIKE N'Grade [0-9]%' THEN 1 ELSE 0 END,
    CASE WHEN d.[Description] LIKE N'%Grade [0-9]%' THEN 1 ELSE 0 END
FROM [dbo].[Department] d
WHERE d.[OrganizationId] IS NOT NULL AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]) AND (d.[Name] LIKE N'Grade [0-9]%' OR d.[Description] LIKE N'%Grade [0-9]%');
INSERT INTO @orgs ([OrganizationId], [Units], [UnitChecksum])
SELECT d.[OrganizationId], COUNT(*), ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM(d.[Id], d.[Code], d.[ParentDepartmentId], d.[DepartmentKind], d.[IsActive], d.[AssetTagPrefix])), 0)
FROM [dbo].[Department] d WHERE d.[OrganizationId] IN (SELECT [OrganizationId] FROM @rn) GROUP BY d.[OrganizationId];
-- New name already used by another unit with the same parent in the same company.
INSERT INTO @problems
SELECT N'Name collision in company ' + CAST(r.[OrganizationId] AS NVARCHAR(10)) + N': unit ' + CAST(r.[Id] AS NVARCHAR(10)) + N' ' + r.[OldName] + N' would become ' + r.[NewName] + N', already used by unit ' + CAST(x.[Id] AS NVARCHAR(10))
FROM @rn r JOIN [dbo].[Department] x
  ON x.[OrganizationId] = r.[OrganizationId] AND x.[Id] <> r.[Id] AND x.[Name] = r.[NewName]
 AND ISNULL(x.[ParentDepartmentId], -1) = ISNULL(r.[ParentId], -1)
WHERE r.[NameChanges] = 1 AND NOT EXISTS (SELECT 1 FROM @rn y WHERE y.[Id] = x.[Id] AND y.[NameChanges] = 1);
INSERT INTO @problems
SELECT N'Name collision in company ' + CAST([OrganizationId] AS NVARCHAR(10)) + N': ' + CAST(COUNT(*) AS NVARCHAR(10)) + N' units would all become ' + [NewName]
FROM @rn WHERE [NameChanges] = 1 GROUP BY [OrganizationId], ISNULL([ParentId], -1), [NewName] HAVING COUNT(*) > 1;
-- 'Grade' text these rules do not fix, in a company in scope (verify requires zero, so stop and fix it by hand first).
INSERT INTO @problems
SELECT N'Grade text the rules do not fix (company ' + CAST(d.[OrganizationId] AS NVARCHAR(10)) + N', unit ' + CAST(d.[Id] AS NVARCHAR(10)) + N'): '
    + LEFT(ISNULL(r.[NewName], d.[Name]) + N' / ' + ISNULL(ISNULL(r.[NewDesc], d.[Description]), N''), 300)
FROM [dbo].[Department] d LEFT JOIN @rn r ON r.[Id] = d.[Id]
WHERE d.[OrganizationId] IN (SELECT [OrganizationId] FROM @orgs) AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name])
  AND ((N' ' + ISNULL(ISNULL(r.[NewName], d.[Name]), N'') + N' ' LIKE N'%[^a-z]grade[^a-z]%' OR N' ' + ISNULL(ISNULL(r.[NewName], d.[Name]), N'') + N' ' LIKE N'%[^a-z]grades[^a-z]%') OR (N' ' + ISNULL(ISNULL(r.[NewDesc], d.[Description]), N'') + N' ' LIKE N'%[^a-z]grade[^a-z]%' OR N' ' + ISNULL(ISNULL(r.[NewDesc], d.[Description]), N'') + N' ' LIKE N'%[^a-z]grades[^a-z]%'));
IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    DECLARE @p NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems), 2000);
    RAISERROR(N'03c NOT RUN: precheck problems: %s', 16, 1, @p);
    RETURN;
END
SELECT @snapBefore = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @snapBefore = @snapBefore + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @snapBefore = @snapBefore + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @snapBefore = @snapBefore + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
SELECT @snapBefore = @snapBefore + N';Units=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';UnitChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [OrganizationId], [Code], [ParentDepartmentId], [DepartmentKind], [IsActive], [AssetTagPrefix])), 0) AS NVARCHAR(20))
FROM [dbo].[Department];

BEGIN TRANSACTION;

INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
SELECT @actor, N'Migration116.UnitNames.Name', N'Department', CAST([Id] AS NVARCHAR(20)), [OldName], [NewName], @now, @now, 1, [OrganizationId]
FROM @rn WHERE [NameChanges] = 1;
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
SELECT @actor, N'Migration116.UnitNames.Description', N'Department', CAST([Id] AS NVARCHAR(20)), [OldDesc], [NewDesc], @now, @now, 1, [OrganizationId]
FROM @rn WHERE [DescChanges] = 1;

UPDATE d SET d.[Name] = r.[NewName], d.[UpdatedAt] = @now
FROM [dbo].[Department] d JOIN @rn r ON r.[Id] = d.[Id]
WHERE r.[NameChanges] = 1 AND d.[OrganizationId] = r.[OrganizationId] AND d.[Name] = r.[OldName];
SET @names = @@ROWCOUNT;
IF @names <> (SELECT COUNT(*) FROM @rn WHERE [NameChanges] = 1)
    THROW 51171, N'03c: not every planned name was renamed exactly once.', 1;
UPDATE d SET d.[Description] = r.[NewDesc], d.[UpdatedAt] = @now
FROM [dbo].[Department] d JOIN @rn r ON r.[Id] = d.[Id]
WHERE r.[DescChanges] = 1 AND d.[OrganizationId] = r.[OrganizationId] AND d.[Description] = r.[OldDesc];
SET @descs = @@ROWCOUNT;
IF @descs <> (SELECT COUNT(*) FROM @rn WHERE [DescChanges] = 1)
    THROW 51172, N'03c: not every planned description was changed exactly once.', 1;
IF EXISTS (SELECT 1 FROM [dbo].[Department] d WHERE d.[OrganizationId] IN (SELECT [OrganizationId] FROM @orgs) AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name])
           AND ((N' ' + ISNULL([Name], N'') + N' ' LIKE N'%[^a-z]grade[^a-z]%' OR N' ' + ISNULL([Name], N'') + N' ' LIKE N'%[^a-z]grades[^a-z]%') OR (N' ' + ISNULL([Description], N'') + N' ' LIKE N'%[^a-z]grade[^a-z]%' OR N' ' + ISNULL([Description], N'') + N' ' LIKE N'%[^a-z]grades[^a-z]%')))
    THROW 51173, N'03c: Grade text remains in a company in scope.', 1;
IF EXISTS (SELECT 1 FROM @orgs o
           WHERE o.[Units] <> (SELECT COUNT(*) FROM [dbo].[Department] d WHERE d.[OrganizationId] = o.[OrganizationId])
              OR o.[UnitChecksum] <> (SELECT ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM(d.[Id], d.[Code], d.[ParentDepartmentId], d.[DepartmentKind], d.[IsActive], d.[AssetTagPrefix])), 0)
                                      FROM [dbo].[Department] d WHERE d.[OrganizationId] = o.[OrganizationId]))
    THROW 51174, N'03c: a company unit count or structure (codes, parents, kinds) changed.', 1;
SELECT @snapAfter = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @snapAfter = @snapAfter + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @snapAfter = @snapAfter + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @snapAfter = @snapAfter + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
SELECT @snapAfter = @snapAfter + N';Units=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';UnitChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [OrganizationId], [Code], [ParentDepartmentId], [DepartmentKind], [IsActive], [AssetTagPrefix])), 0) AS NVARCHAR(20))
FROM [dbo].[Department];
IF @snapAfter <> @snapBefore
BEGIN
    DECLARE @msg NVARCHAR(2048) = N'03c: snapshot changed (before ' + @snapBefore + N' / after ' + @snapAfter + N')';
    THROW 51175, @msg, 1;
END
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
SELECT @actor, N'Migration116.UnitNames', N'Organization', CAST(o.[OrganizationId] AS NVARCHAR(20)), NULL,
    N'Org=' + CAST(o.[OrganizationId] AS NVARCHAR(10)) + N';Units=' + CAST(o.[Units] AS NVARCHAR(10)) + N';UnitChecksum=' + CAST(o.[UnitChecksum] AS NVARCHAR(20))
    + N';Names=' + CAST((SELECT COUNT(*) FROM @rn r WHERE r.[OrganizationId] = o.[OrganizationId] AND r.[NameChanges] = 1) AS NVARCHAR(10))
    + N';Descriptions=' + CAST((SELECT COUNT(*) FROM @rn r WHERE r.[OrganizationId] = o.[OrganizationId] AND r.[DescChanges] = 1) AS NVARCHAR(10))
    + N'|Snapshot=' + @snapAfter,
    @now, @now, 1, o.[OrganizationId]
FROM @orgs o;

COMMIT TRANSACTION;

SELECT N'UNIT_NAMES_116_OK' AS RESULT, (SELECT COUNT(*) FROM @orgs) AS companies, @names AS names_renamed, @descs AS descriptions_changed,
    @snapAfter AS snapshot_unchanged;
