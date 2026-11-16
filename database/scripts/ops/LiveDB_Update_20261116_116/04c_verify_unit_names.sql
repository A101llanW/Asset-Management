-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 04c_verify_unit_names  READ-ONLY.  Step 03c of migration 116 (all companies).
-- Expected RESULT: ALL_PASS. Checks, for every company 03c changed (its Migration116.UnitNames rows):
--   zero 'Grade' in unit names and descriptions; unit count and structure checksum (id, code, parent, kind, active,
--   tag initials) equal to what 03c recorded; every audited name / description still has its new value; and the
--   whole-database snapshot (assets, tag checksum, print history, open requisitions, units) equal to 03c's.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'04c_verify NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
DECLARE @keep TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [Name] NVARCHAR(400) NOT NULL);
INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES (1611, 13, N'ZZ-QA3-Class-1S'), (1613, 13, N'ZZ-QA3-Grade-1'), (1614, 13, N'ZZ-QA3-Class-1Q'), (1615, 13, N'ZZ-QA3-Class-1R');
DECLARE @snap NVARCHAR(4000), @recorded NVARCHAR(MAX);
DECLARE @fail TABLE ([Check] NVARCHAR(600));
DECLARE @done TABLE ([OrganizationId] INT PRIMARY KEY, [Recorded] NVARCHAR(MAX) NOT NULL);
INSERT INTO @done ([OrganizationId], [Recorded])
SELECT CAST([EntityId] AS INT), MAX([NewValues]) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.UnitNames' GROUP BY [EntityId];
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
IF NOT EXISTS (SELECT 1 FROM @done) INSERT INTO @fail VALUES (N'03c has not run (no Migration116.UnitNames rows)');
SELECT TOP 1 @recorded = [Recorded] FROM @done;
IF @recorded IS NOT NULL AND RIGHT(@recorded, LEN(N'|Snapshot=' + @snap)) <> N'|Snapshot=' + @snap
    INSERT INTO @fail VALUES (N'snapshot differs from 03c: now ' + @snap);
INSERT INTO @fail
SELECT N'company ' + CAST(o.[OrganizationId] AS NVARCHAR(10)) + N': Grade text remains: ' + LEFT(d.[Name] + N' / ' + ISNULL(d.[Description], N''), 200)
FROM @done o JOIN [dbo].[Department] d ON d.[OrganizationId] = o.[OrganizationId]
WHERE NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]) AND ((N' ' + ISNULL(d.[Name], N'') + N' ' LIKE N'%[^a-z]grade[^a-z]%' OR N' ' + ISNULL(d.[Name], N'') + N' ' LIKE N'%[^a-z]grades[^a-z]%') OR (N' ' + ISNULL(d.[Description], N'') + N' ' LIKE N'%[^a-z]grade[^a-z]%' OR N' ' + ISNULL(d.[Description], N'') + N' ' LIKE N'%[^a-z]grades[^a-z]%'));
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
