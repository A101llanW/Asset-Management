-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 02c_precheck_unit_names  READ-ONLY.  Step 03c of migration 116 (all companies).
-- Rename rules (all companies, every unit kind; codes unchanged):
--   Name        LIKE 'Grade [0-9]%'   ->  'Year' + the rest      ('Grade 10A' -> 'Year 10A', 'Grade 7 homerooms' -> 'Year 7 homerooms')
--   Description LIKE '%Grade [0-9]%'  ->  every 'Grade ' becomes 'Year ' in that description
-- Never touched (Allan 2026-11-16 13:53 EAT "IGNORE"; matched by Id + company + exact name, @keep):
--   Test-WF (org 13) 1613 'ZZ-QA3-Grade-1' and its classes 1611, 1614, 1615 keep their names and descriptions and are
--   not counted as leftover 'Grade' text in 02c / 04c.
-- Lists, per company, how many unit names / descriptions 03c would change, any name collision, and any 'Grade'
-- text the rules would not fix (04c requires zero 'Grade' in names and descriptions of every company in scope).
-- Expected RESULT: READY (or ALREADY_APPLIED). FAIL = stop and send the output.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'02c_precheck NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
DECLARE @keep TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [Name] NVARCHAR(400) NOT NULL);
INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES (1611, 13, N'ZZ-QA3-Class-1S'), (1613, 13, N'ZZ-QA3-Grade-1'), (1614, 13, N'ZZ-QA3-Class-1Q'), (1615, 13, N'ZZ-QA3-Class-1R');
DECLARE @rn TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [ParentId] INT NULL,
    [OldName] NVARCHAR(400) NOT NULL, [NewName] NVARCHAR(400) NOT NULL, [OldDesc] NVARCHAR(1000) NULL, [NewDesc] NVARCHAR(1000) NULL,
    [NameChanges] BIT NOT NULL, [DescChanges] BIT NOT NULL);
DECLARE @orgs TABLE ([OrganizationId] INT PRIMARY KEY, [Units] INT NOT NULL, [UnitChecksum] INT NOT NULL);
DECLARE @problems TABLE ([Problem] NVARCHAR(600) NOT NULL);
DECLARE @snap NVARCHAR(4000);
IF EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames')
BEGIN
    SELECT N'ALREADY_APPLIED' AS RESULT,
        (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames') AS companies_done;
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
SELECT @snap = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @snap = @snap + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @snap = @snap + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @snap = @snap + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
SELECT @snap = @snap + N';Units=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';UnitChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [OrganizationId], [Code], [ParentDepartmentId], [DepartmentKind], [IsActive], [AssetTagPrefix])), 0) AS NVARCHAR(20))
FROM [dbo].[Department];
SELECT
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
