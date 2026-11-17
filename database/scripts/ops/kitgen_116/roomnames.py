# Step 03c of the 116 kit (Allan 2026-11-16): stored unit names 'Grade nX' -> 'Year nX' (e.g. 'Grade 10A' -> 'Year 10A'),
# for every company that has them, by Id, set-based. Codes, tags, parents and kinds are never changed.
from common import HDR, DBGUARD, BACKUPGUARD, KEEP, KEEP_UNITS, not_kept

def has_grade(expr):
    # 'Grade' / 'Grades' as a word (not 'Upgrade'); a hyphen or digit next to it still counts.
    e = "N' ' + ISNULL(" + expr + ", N'') + N' '"
    return "(" + e + " LIKE N'%[^a-z]grade[^a-z]%' OR " + e + " LIKE N'%[^a-z]grades[^a-z]%')"

# The rename rules (one place; precheck, change, verify and rollback all use these).
RULES = """-- Rename rules (all companies, every unit kind; codes unchanged):
--   Name        LIKE 'Grade [0-9]%'   ->  'Year' + the rest      ('Grade 10A' -> 'Year 10A', 'Grade 7 homerooms' -> 'Year 7 homerooms')
--   Description LIKE '%Grade [0-9]%'  ->  every 'Grade ' becomes 'Year ' in that description
-- Never touched (Allan 2026-11-16 13:53 EAT "IGNORE"; matched by Id + company + exact name, @keep):
--   Test-WF (org 13) 1613 'ZZ-QA3-Grade-1' and its classes 1611, 1614, 1615 keep their names and descriptions and are
--   not counted as leftover 'Grade' text in 02c / 04c.
"""

SNAP_ALL = """SELECT @{V} = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @{V} = @{V} + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @{V} = @{V} + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @{V} = @{V} + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
SELECT @{V} = @{V} + N';Units=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';UnitChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [OrganizationId], [Code], [ParentDepartmentId], [DepartmentKind], [IsActive], [AssetTagPrefix])), 0) AS NVARCHAR(20))
FROM [dbo].[Department];
"""

DECLS = KEEP + """DECLARE @rn TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [ParentId] INT NULL,
    [OldName] NVARCHAR(400) NOT NULL, [NewName] NVARCHAR(400) NOT NULL, [OldDesc] NVARCHAR(1000) NULL, [NewDesc] NVARCHAR(1000) NULL,
    [NameChanges] BIT NOT NULL, [DescChanges] BIT NOT NULL);
DECLARE @orgs TABLE ([OrganizationId] INT PRIMARY KEY, [Units] INT NOT NULL, [UnitChecksum] INT NOT NULL);
DECLARE @problems TABLE ([Problem] NVARCHAR(600) NOT NULL);
"""

# Candidate rows, the companies in scope (with their unit count / structure checksum), and every problem.
PLAN = """DELETE FROM @rn; DELETE FROM @orgs; DELETE FROM @problems;
INSERT INTO @rn ([Id], [OrganizationId], [ParentId], [OldName], [NewName], [OldDesc], [NewDesc], [NameChanges], [DescChanges])
SELECT d.[Id], d.[OrganizationId], d.[ParentDepartmentId], d.[Name],
    CASE WHEN d.[Name] LIKE N'Grade [0-9]%' THEN N'Year' + SUBSTRING(d.[Name], 6, 400) ELSE d.[Name] END,
    d.[Description],
    CASE WHEN d.[Description] LIKE N'%Grade [0-9]%' THEN REPLACE(d.[Description], N'Grade ', N'Year ') ELSE d.[Description] END,
    CASE WHEN d.[Name] LIKE N'Grade [0-9]%' THEN 1 ELSE 0 END,
    CASE WHEN d.[Description] LIKE N'%Grade [0-9]%' THEN 1 ELSE 0 END
FROM [dbo].[Department] d
WHERE d.[OrganizationId] IS NOT NULL AND """ + not_kept('d') + """ AND (d.[Name] LIKE N'Grade [0-9]%' OR d.[Description] LIKE N'%Grade [0-9]%');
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
WHERE d.[OrganizationId] IN (SELECT [OrganizationId] FROM @orgs) AND """ + not_kept('d') + """
  AND (""" + has_grade("ISNULL(r.[NewName], d.[Name])") + """ OR """ + has_grade("ISNULL(r.[NewDesc], d.[Description])") + """);
"""

def precheck():
    return HDR + """-- 02c_precheck_unit_names  READ-ONLY.  Step 03c of migration 116 (all companies).
""" + RULES + """-- Lists, per company, how many unit names / descriptions 03c would change, any name collision, and any 'Grade'
-- text the rules would not fix (04c requires zero 'Grade' in names and descriptions of every company in scope).
-- Expected RESULT: READY (or ALREADY_APPLIED). FAIL = stop and send the output.
SET NOCOUNT ON;
""" + DBGUARD.replace('{STEP}', '02c_precheck') + DECLS + """DECLARE @snap NVARCHAR(4000);
IF EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames')
BEGIN
    SELECT N'ALREADY_APPLIED' AS RESULT,
        (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames') AS companies_done;
    RETURN;
END
""" + PLAN + SNAP_ALL.replace('{V}', 'snap') + """SELECT
    CASE WHEN EXISTS (SELECT 1 FROM @problems) THEN N'FAIL' ELSE N'READY' END AS RESULT,
    (SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems) AS problems,
    (SELECT COUNT(*) FROM @orgs) AS companies_in_scope,
    (SELECT SUM(CAST([NameChanges] AS INT)) FROM @rn) AS names_to_rename,
    (SELECT SUM(CAST([DescChanges] AS INT)) FROM @rn) AS descriptions_to_change,
    (SELECT STRING_AGG(CAST(N'org ' + CAST(o.[OrganizationId] AS NVARCHAR(10)) + N': names ' + CAST(ISNULL(x.[n], 0) AS NVARCHAR(10))
        + N' (rooms ' + CAST(ISNULL(x.[rooms], 0) AS NVARCHAR(10)) + N', classes ' + CAST(ISNULL(x.[classes], 0) AS NVARCHAR(10))
        + N', Years ' + CAST(ISNULL(x.[years], 0) AS NVARCHAR(10)) + N', groups ' + CAST(ISNULL(x.[groups], 0) AS NVARCHAR(10))
        + N'), descriptions ' + CAST(ISNULL(x.[descs], 0) AS NVARCHAR(10)) + N', units ' + CAST(o.[Units] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ')
        WITHIN GROUP (ORDER BY o.[OrganizationId])
     FROM @orgs o LEFT JOIN (
        SELECT r.[OrganizationId], SUM(CAST(r.[NameChanges] AS INT)) AS [n], SUM(CAST(r.[DescChanges] AS INT)) AS [descs],
            SUM(CASE WHEN r.[NameChanges] = 1 AND d.[DepartmentKind] = 4 THEN 1 ELSE 0 END) AS [rooms],
            SUM(CASE WHEN r.[NameChanges] = 1 AND d.[DepartmentKind] = 2 THEN 1 ELSE 0 END) AS [classes],
            SUM(CASE WHEN r.[NameChanges] = 1 AND d.[DepartmentKind] = 1 THEN 1 ELSE 0 END) AS [years],
            SUM(CASE WHEN r.[NameChanges] = 1 AND d.[DepartmentKind] IN (0, 3) THEN 1 ELSE 0 END) AS [groups]
        FROM @rn r JOIN [dbo].[Department] d ON d.[Id] = r.[Id] GROUP BY r.[OrganizationId]) x ON x.[OrganizationId] = o.[OrganizationId]) AS per_company,
    (SELECT STRING_AGG(CAST(CAST([Id] AS NVARCHAR(10)) + N' ' + [OldName] + N' -> ' + [NewName] AS NVARCHAR(MAX)), N'; ') WITHIN GROUP (ORDER BY [OrganizationId], [Id])
     FROM (SELECT TOP 15 * FROM @rn WHERE [NameChanges] = 1 ORDER BY [OrganizationId], [Id]) s) AS first_15_renames,
    (SELECT COUNT(*) FROM [dbo].[Department] d JOIN @keep k ON k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]) AS kept_units_left_as_is,
    @snap AS snapshot;
"""

def change():
    return HDR + """-- 03c_unit_names  CHANGE (one transaction, XACT_ABORT).  Step 03c of migration 116 (all companies).
""" + RULES + """-- Refuses unless a verified COPY_ONLY pre_116 backup finished in the last 2 hours and every 02c check passes again.
-- Writes one AuditLog row per changed name (Migration116.UnitNames.Name) and description (.Description) with the
-- exact old and new text (used by rollback/99c), and one Migration116.UnitNames row per company with its unit
-- count, structure checksum (id, code, parent, kind, active, tag initials) and the whole-database snapshot.
-- THROWs (nothing kept) if assets, tags, print history, open requisitions, unit count or structure changed.
-- Independent of 03a / 03b (touches only Department.Name / Description). Run after 03b.
-- Expected RESULT: UNIT_NAMES_116_OK with counts (or ALREADY_APPLIED).
SET NOCOUNT ON;
SET XACT_ABORT ON;
""" + DBGUARD.replace('{STEP}', '03c') + BACKUPGUARD.replace('{STEP}', '03c') + DECLS + """DECLARE @snapBefore NVARCHAR(4000), @snapAfter NVARCHAR(4000), @now DATETIME = GETUTCDATE();
DECLARE @actor NVARCHAR(256) = LEFT(N'migration116:' + SUSER_SNAME(), 256);
DECLARE @names INT = 0, @descs INT = 0;
IF EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames')
BEGIN
    SELECT N'ALREADY_APPLIED' AS RESULT;
    RETURN;
END
""" + PLAN + """IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    DECLARE @p NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems), 2000);
    RAISERROR(N'03c NOT RUN: precheck problems: %s', 16, 1, @p);
    RETURN;
END
""" + SNAP_ALL.replace('{V}', 'snapBefore') + """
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
IF EXISTS (SELECT 1 FROM [dbo].[Department] d WHERE d.[OrganizationId] IN (SELECT [OrganizationId] FROM @orgs) AND """ + not_kept('d') + """
           AND (""" + has_grade("[Name]") + """ OR """ + has_grade("[Description]") + """))
    THROW 51173, N'03c: Grade text remains in a company in scope.', 1;
IF EXISTS (SELECT 1 FROM @orgs o
           WHERE o.[Units] <> (SELECT COUNT(*) FROM [dbo].[Department] d WHERE d.[OrganizationId] = o.[OrganizationId])
              OR o.[UnitChecksum] <> (SELECT ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM(d.[Id], d.[Code], d.[ParentDepartmentId], d.[DepartmentKind], d.[IsActive], d.[AssetTagPrefix])), 0)
                                      FROM [dbo].[Department] d WHERE d.[OrganizationId] = o.[OrganizationId]))
    THROW 51174, N'03c: a company unit count or structure (codes, parents, kinds) changed.', 1;
""" + SNAP_ALL.replace('{V}', 'snapAfter') + """IF @snapAfter <> @snapBefore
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
"""

def verify():
    return HDR + """-- 04c_verify_unit_names  READ-ONLY.  Step 03c of migration 116 (all companies).
-- Expected RESULT: ALL_PASS. Checks, for every company 03c changed (its Migration116.UnitNames rows):
--   zero 'Grade' in unit names and descriptions; unit count and structure checksum (id, code, parent, kind, active,
--   tag initials) equal to what 03c recorded; every audited name / description still has its new value; and the
--   whole-database snapshot (assets, tag checksum, print history, open requisitions, units) equal to 03c's.
SET NOCOUNT ON;
""" + DBGUARD.replace('{STEP}', '04c_verify') + KEEP + """DECLARE @snap NVARCHAR(4000), @recorded NVARCHAR(MAX);
DECLARE @fail TABLE ([Check] NVARCHAR(600));
DECLARE @done TABLE ([OrganizationId] INT PRIMARY KEY, [Recorded] NVARCHAR(MAX) NOT NULL);
INSERT INTO @done ([OrganizationId], [Recorded])
SELECT CAST([EntityId] AS INT), MAX([NewValues]) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames' GROUP BY [EntityId];
""" + SNAP_ALL.replace('{V}', 'snap') + """IF NOT EXISTS (SELECT 1 FROM @done) INSERT INTO @fail VALUES (N'03c has not run (no Migration116.UnitNames rows)');
SELECT TOP 1 @recorded = [Recorded] FROM @done;
IF @recorded IS NOT NULL AND RIGHT(@recorded, LEN(N'|Snapshot=' + @snap)) <> N'|Snapshot=' + @snap
    INSERT INTO @fail VALUES (N'snapshot differs from 03c: now ' + @snap);
INSERT INTO @fail
SELECT N'company ' + CAST(o.[OrganizationId] AS NVARCHAR(10)) + N': Grade text remains: ' + LEFT(d.[Name] + N' / ' + ISNULL(d.[Description], N''), 200)
FROM @done o JOIN [dbo].[Department] d ON d.[OrganizationId] = o.[OrganizationId]
WHERE """ + not_kept('d') + """ AND (""" + has_grade("d.[Name]") + """ OR """ + has_grade("d.[Description]") + """);
INSERT INTO @fail
SELECT N'kept unit ' + CAST(k.[Id] AS NVARCHAR(10)) + N' has a 03c audit row (it must stay untouched)'
FROM @keep k WHERE EXISTS (SELECT 1 FROM [dbo].[AuditLog] a WHERE a.[Action] IN (N'Migration116.UnitNames.Name', N'Migration116.UnitNames.Description')
    AND a.[EntityId] = CAST(k.[Id] AS NVARCHAR(20)) AND a.[OrganizationId] = k.[OrganizationId]);
INSERT INTO @fail
SELECT N'company ' + CAST(o.[OrganizationId] AS NVARCHAR(10)) + N': unit count or structure changed since 03c'
FROM @done o
WHERE CHARINDEX(N'Org=' + CAST(o.[OrganizationId] AS NVARCHAR(10))
        + N';Units=' + CAST((SELECT COUNT(*) FROM [dbo].[Department] d WHERE d.[OrganizationId] = o.[OrganizationId]) AS NVARCHAR(10))
        + N';UnitChecksum=' + CAST((SELECT ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM(d.[Id], d.[Code], d.[ParentDepartmentId], d.[DepartmentKind], d.[IsActive], d.[AssetTagPrefix])), 0)
                                    FROM [dbo].[Department] d WHERE d.[OrganizationId] = o.[OrganizationId]) AS NVARCHAR(20)) + N';', o.[Recorded]) <> 1;
INSERT INTO @fail
SELECT N'unit ' + a.[EntityId] + N' name is not the 03c value ' + a.[NewValues]
FROM [dbo].[AuditLog] a LEFT JOIN [dbo].[Department] d ON d.[Id] = TRY_CAST(a.[EntityId] AS INT)
WHERE a.[Action] = N'Migration116.UnitNames.Name' AND (d.[Id] IS NULL OR d.[Name] <> a.[NewValues]);
INSERT INTO @fail
SELECT N'unit ' + a.[EntityId] + N' description is not the 03c value'
FROM [dbo].[AuditLog] a LEFT JOIN [dbo].[Department] d ON d.[Id] = TRY_CAST(a.[EntityId] AS INT)
WHERE a.[Action] = N'Migration116.UnitNames.Description' AND (d.[Id] IS NULL OR ISNULL(d.[Description], N'') <> ISNULL(a.[NewValues], N''));
SELECT CASE WHEN EXISTS (SELECT 1 FROM @fail) THEN N'FAIL' ELSE N'ALL_PASS' END AS RESULT,
    (SELECT STRING_AGG(CAST([Check] AS NVARCHAR(MAX)), N' | ') FROM @fail) AS failed,
    (SELECT COUNT(*) FROM @done) AS companies,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames.Name') AS names_renamed,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames.Description') AS descriptions_changed,
    (SELECT COUNT(*) FROM [dbo].[Department] d JOIN @keep k ON k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]) AS kept_units_left_as_is,
    @snap AS snapshot_now;
"""

def rollback():
    return HDR + """-- 99c_ROLLBACK_unit_names  DO NOT RUN unless Allan decides to undo step 03c only.
-- Puts back the exact old unit names and descriptions recorded by 03c (AuditLog Migration116.UnitNames.Name /
-- .Description), only where the unit still has the 03c value (later hand edits are kept). Codes and tags were never
-- changed. The full rollback of 116 is still: stop the site and restore the 01_backup .bak.
-- Safety: edit @confirm to N'YES' before running. Expected RESULT: ROLLBACK_UNIT_NAMES_OK.
SET NOCOUNT ON;
SET XACT_ABORT ON;
""" + DBGUARD.replace('{STEP}', '99c_rollback') + """DECLARE @confirm NVARCHAR(10) = N'NO';
IF @confirm <> N'YES'
BEGIN
    RAISERROR(N'99c_rollback NOT RUN: set @confirm to YES first.', 16, 1);
    RETURN;
END
""" + KEEP + """DECLARE @now DATETIME = GETUTCDATE(), @names INT = 0, @descs INT = 0;
BEGIN TRANSACTION;
UPDATE d SET d.[Name] = a.[OldValues], d.[UpdatedAt] = @now
FROM [dbo].[Department] d JOIN [dbo].[AuditLog] a ON a.[Action] = N'Migration116.UnitNames.Name' AND TRY_CAST(a.[EntityId] AS INT) = d.[Id]
WHERE d.[Name] = a.[NewValues] AND a.[OldValues] IS NOT NULL AND """ + not_kept('d') + """;
SET @names = @@ROWCOUNT;
UPDATE d SET d.[Description] = a.[OldValues], d.[UpdatedAt] = @now
FROM [dbo].[Department] d JOIN [dbo].[AuditLog] a ON a.[Action] = N'Migration116.UnitNames.Description' AND TRY_CAST(a.[EntityId] AS INT) = d.[Id]
WHERE ISNULL(d.[Description], N'') = ISNULL(a.[NewValues], N'') AND """ + not_kept('d') + """;
SET @descs = @@ROWCOUNT;
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
VALUES (LEFT(N'migration116:' + SUSER_SNAME(), 256), N'Migration116.UnitNames.Rollback', N'Department', NULL, NULL,
    N'Names=' + CAST(@names AS NVARCHAR(10)) + N';Descriptions=' + CAST(@descs AS NVARCHAR(10)), @now, @now, 1, NULL);
-- The per-company markers go, so 02c / 03c can be used again later.
UPDATE [dbo].[AuditLog] SET [Action] = N'Migration116.UnitNames.RolledBack' WHERE [Action] = N'Migration116.UnitNames';
-- The per-row rows are marked too (they keep the old / new text), so a later 03c / 04c counts only its own rows.
UPDATE [dbo].[AuditLog] SET [Action] = [Action] + N'.RolledBack' WHERE [Action] IN (N'Migration116.UnitNames.Name', N'Migration116.UnitNames.Description');
COMMIT TRANSACTION;
SELECT N'ROLLBACK_UNIT_NAMES_OK' AS RESULT, @names AS names_restored, @descs AS descriptions_restored;
"""
