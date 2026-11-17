-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 04_verify  READ-ONLY.  Variant: SIM_LIVE_PATH_org21
-- Purpose: migration 116 company sections for organization 21 (Nairobi International School).
-- Expected RESULT: ALL_PASS. Otherwise the failed checks are listed. Run right after 03b (the snapshot check
-- compares assets / tags / print history / open requisitions with the values 03b recorded).
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'04_verify NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL OR COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
BEGIN
    SELECT N'FAIL' AS RESULT, N'116 schema missing' AS failed;
    RETURN;
END
DECLARE @org INT = 21;
DECLARE @orgName NVARCHAR(400) = N'Nairobi International School';
DECLARE @sections TABLE ([Code] NVARCHAR(20) PRIMARY KEY, [Name] NVARCHAR(100) NOT NULL, [ParentCode] NVARCHAR(20) NULL, [DisplayOrder] INT NOT NULL, [LegacyPrefixKey] NVARCHAR(200) NULL);
INSERT INTO @sections ([Code], [Name], [ParentCode], [DisplayOrder], [LegacyPrefixKey]) VALUES
    (N'KG', N'KG', NULL, 1, N'AssetTag.Prefix.Section.KG'),
    (N'PREP', N'Prep', NULL, 2, N'AssetTag.Prefix.Section.Prep'),
    (N'MIDDLE', N'Middle School', NULL, 3, NULL),
    (N'SENIOR', N'Senior School', NULL, 4, N'AssetTag.Prefix.Section.Senior'),
    (N'OLEVEL', N'O levels', N'SENIOR', 1, NULL),
    (N'ALEVEL', N'A levels', N'SENIOR', 2, NULL);
DECLARE @years TABLE ([Id] INT PRIMARY KEY, [Code] NVARCHAR(80) NOT NULL, [YearNo] INT NOT NULL, [SectionCode] NVARCHAR(20) NOT NULL);
INSERT INTO @years ([Id], [Code], [YearNo], [SectionCode]) VALUES
    (1550, N'G02', 2, N'PREP'),
    (1554, N'G03', 3, N'PREP'),
    (1558, N'G04', 4, N'PREP'),
    (1562, N'G05', 5, N'PREP'),
    (1566, N'G06', 6, N'PREP'),
    (1569, N'G07', 7, N'MIDDLE'),
    (1574, N'G08', 8, N'MIDDLE'),
    (1578, N'G09', 9, N'MIDDLE'),
    (1533, N'G10', 10, N'OLEVEL'),
    (1536, N'G11', 11, N'OLEVEL'),
    (1541, N'G12', 12, N'ALEVEL'),
    (1545, N'G13', 13, N'ALEVEL');
DECLARE @units TABLE ([Id] INT PRIMARY KEY, [Code] NVARCHAR(80) NOT NULL, [ExpectedParentId] INT NULL, [SectionCode] NVARCHAR(20) NOT NULL);
INSERT INTO @units ([Id], [Code], [ExpectedParentId], [SectionCode]) VALUES
    (3801, N'DINING-PREPLUNCHA', 1502, N'PREP'),
    (3802, N'ENTERTAIN-PREPMUSICR', 1496, N'PREP'),
    (3803, N'ENTERTAIN-PREPARTROO', 1496, N'PREP'),
    (3804, N'SPORTS-PREPSPORTS', 1503, N'PREP'),
    (3805, N'LS-PREPLEARNI', 1505, N'PREP'),
    (3806, N'COUNSELL-PREPCOUNSE', 1504, N'PREP'),
    (3807, N'ADMIN-PREPRECEPT', 1493, N'PREP'),
    (3808, N'ACADEMICS-PREPLIBRAR', 1492, N'PREP'),
    (3809, N'SPORTS-PREPFIELD', 1503, N'PREP'),
    (3810, N'IT-PREPICTLAB', 1494, N'PREP'),
    (2696, N'KG-OLD', NULL, N'KG');
DECLARE @kgYearId INT = NULL;  -- NULL = use the company's Year with code KG, or create it (live: there is none)
DECLARE @kgCode NVARCHAR(80) = N'KG';
DECLARE @delId INT = 3814;
DECLARE @delCode NVARCHAR(80) = N'G00';
DECLARE @delName NVARCHAR(400) = N'Prep';
DECLARE @delChildren TABLE ([Id] INT PRIMARY KEY, [Code] NVARCHAR(80) NOT NULL);
INSERT INTO @delChildren ([Id], [Code]) VALUES (3816, N'GALAXYA'), (3817, N'GALAXYB'), (3818, N'GALAXYC'), (3819, N'JUNGLEA'), (3820, N'JUNGLEB'), (3821, N'FARMA'), (3822, N'FARMB'), (3823, N'RAINBOW');
DECLARE @keep TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [Name] NVARCHAR(400) NOT NULL);
INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES (1611, 13, N'ZZ-QA3-Class-1S'), (1613, 13, N'ZZ-QA3-Grade-1'), (1614, 13, N'ZZ-QA3-Class-1Q'), (1615, 13, N'ZZ-QA3-Class-1R');
DECLARE @problems TABLE ([Problem] NVARCHAR(400) NOT NULL);
DECLARE @refCols TABLE ([SchemaName] SYSNAME, [TableName] SYSNAME, [ColumnName] SYSNAME, [Snapshot] BIT NOT NULL, [Nullable] BIT NOT NULL);
DECLARE @refCounts TABLE ([ColumnRef] NVARCHAR(300), [Rows] INT);
DECLARE @refSql NVARCHAR(MAX), @bakRefs NVARCHAR(MAX);
DECLARE @planRaw TABLE ([DeptId] INT NOT NULL, [SectionCode] NVARCHAR(20) NOT NULL, [Source] NVARCHAR(40) NOT NULL);
DECLARE @plan TABLE ([DeptId] INT PRIMARY KEY, [SectionCode] NVARCHAR(20) NOT NULL, [Source] NVARCHAR(40) NOT NULL);
DECLARE @kgFound INT = NULL;
DECLARE @planSummary NVARCHAR(MAX), @snap NVARCHAR(4000), @recorded NVARCHAR(MAX), @kg INT;
DECLARE @fail TABLE ([Check] NVARCHAR(400));
SELECT TOP 1 @recorded = [NewValues] FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.Sections' AND [OrganizationId] = @org ORDER BY [Id] DESC;
SELECT @snap = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @snap = @snap + N';OrgAssets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';OrgTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[Asset] WHERE [OrganizationId] = @org;
SELECT @snap = @snap + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @snap = @snap + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @snap = @snap + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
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
SELECT @kg = [Id] FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Code] = @kgCode AND [DepartmentKind] = 1;
IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'116_OrganizationSection.sql') INSERT INTO @fail VALUES (N'history row 116');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Department_OrganizationSection' AND [is_not_trusted] = 0) INSERT INTO @fail VALUES (N'trusted FK_Department_OrganizationSection');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_OrganizationSection_SubGroupNoOwnSettings' AND [is_not_trusted] = 0) INSERT INTO @fail VALUES (N'trusted CK_OrganizationSection_SubGroupNoOwnSettings (re-run 03a)');
INSERT INTO @fail SELECT N'sub-group with own head / deputy / flags / tag prefix: ' + [Code] FROM [dbo].[OrganizationSection]
WHERE [OrganizationId] = @org AND [ParentSectionId] IS NOT NULL
  AND ([HeadUserId] IS NOT NULL OR [DeputyHeadUserId] IS NOT NULL OR [TagPrefix] IS NOT NULL OR [HeadSeesAllAssets] = 1 OR [DeputySeesAllAssets] = 1 OR [DeputyMayApproveWhenHeadAway] = 1 OR [HeadIsAway] = 1);
IF @recorded IS NULL INSERT INTO @fail VALUES (N'Migration116.Sections audit row');
IF @recorded IS NOT NULL AND CHARINDEX(N'Snapshot=' + @snap + N'|', @recorded) <> 1 INSERT INTO @fail VALUES (N'snapshot (assets / tag checksum / print history / open requisitions) differs from 03b: now ' + @snap);
INSERT INTO @fail SELECT N'section missing: ' + s.[Code] FROM @sections s
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[OrganizationSection] x WHERE x.[OrganizationId] = @org AND x.[Code] = s.[Code] AND x.[Name] = s.[Name] AND x.[IsActive] = 1
    AND ((s.[ParentCode] IS NULL AND x.[ParentSectionId] IS NULL)
         OR EXISTS (SELECT 1 FROM [dbo].[OrganizationSection] p WHERE p.[Id] = x.[ParentSectionId] AND p.[OrganizationId] = @org AND p.[Code] = s.[ParentCode])));
IF (SELECT COUNT(*) FROM [dbo].[OrganizationSection] WHERE [OrganizationId] = @org) <> (SELECT COUNT(*) FROM @sections) INSERT INTO @fail VALUES (N'section count');
IF EXISTS (SELECT 1 FROM [dbo].[Department] d JOIN [dbo].[OrganizationSection] s ON s.[Id] = d.[SectionId] WHERE s.[OrganizationId] <> d.[OrganizationId])
    INSERT INTO @fail VALUES (N'cross-company Department.SectionId');
IF EXISTS (SELECT 1 FROM [dbo].[OrganizationSection] c JOIN [dbo].[OrganizationSection] p ON p.[Id] = c.[ParentSectionId] WHERE p.[OrganizationId] <> c.[OrganizationId] OR p.[ParentSectionId] IS NOT NULL)
    INSERT INTO @fail VALUES (N'cross-company or two-level sub-group');
IF @kg IS NULL INSERT INTO @fail VALUES (N'KG Year');
IF @kg IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [dbo].[Department] d JOIN [dbo].[OrganizationSection] s ON s.[Id] = d.[SectionId] WHERE d.[Id] = @kg AND s.[Code] = N'KG')
    INSERT INTO @fail VALUES (N'KG Year not in the KG section');
INSERT INTO @fail SELECT N'Year ' + y.[Code] + N' not in ' + y.[SectionCode] FROM @years y
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Department] d JOIN [dbo].[OrganizationSection] s ON s.[Id] = d.[SectionId] WHERE d.[Id] = y.[Id] AND d.[OrganizationId] = @org AND s.[Code] = y.[SectionCode]);
INSERT INTO @fail SELECT N'unit ' + CAST(u.[Id] AS NVARCHAR(10)) + N' not in ' + u.[SectionCode] FROM @units u
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Department] d JOIN [dbo].[OrganizationSection] s ON s.[Id] = d.[SectionId] WHERE d.[Id] = u.[Id] AND d.[OrganizationId] = @org AND s.[Code] = u.[SectionCode]);
IF @delId IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId) INSERT INTO @fail VALUES (N'unit ' + CAST(@delId AS NVARCHAR(10)) + N' still exists');
    IF EXISTS (SELECT 1 FROM @refCounts WHERE [Rows] > 0)
        INSERT INTO @fail SELECT N'reference to deleted unit: ' + [ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) FROM @refCounts WHERE [Rows] > 0;
    INSERT INTO @fail SELECT N'class ' + CAST(c.[Id] AS NVARCHAR(10)) + N' not under the KG Year in KG' FROM @delChildren c
    WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Department] d JOIN [dbo].[OrganizationSection] s ON s.[Id] = d.[SectionId]
                      WHERE d.[Id] = c.[Id] AND d.[ParentDepartmentId] = @kg AND s.[Code] = N'KG');
END
IF EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [OrganizationId] = @org AND (
    ([DepartmentKind] = 1 AND ([Name] LIKE N'Grade [0-9]' OR [Name] LIKE N'Grade [0-9][0-9]'))
    OR ([DepartmentKind] = 3 AND ([Name] LIKE N'Grade [0-9] homerooms' OR [Name] LIKE N'Grade [0-9][0-9] homerooms'))))
    INSERT INTO @fail VALUES (N'Grade-named Years / homeroom groups remain');
IF (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [OrganizationId] = @org AND [Name] IN (N'Section Head', N'Section Head (incl. person requests)')) <> 2
    INSERT INTO @fail VALUES (N'Section Head stage roles');
SELECT @planSummary = STRING_AGG(CAST(x.[Label] + N'=' + CAST(x.[Units] AS NVARCHAR(10)) + N' (Years ' + CAST(x.[Years] AS NVARCHAR(10))
        + N', classes ' + CAST(x.[Classes] AS NVARCHAR(10)) + N', groups ' + CAST(x.[Groups] AS NVARCHAR(10)) + N', rooms ' + CAST(x.[Rooms] AS NVARCHAR(10))
        + N', assets ' + CAST(x.[Assets] AS NVARCHAR(10)) + N')' AS NVARCHAR(MAX)), N'; ') WITHIN GROUP (ORDER BY x.[Ord])
FROM (
    SELECT ISNULL(s.[Code], N'SCHOOL-WIDE') AS [Label], ISNULL(s.[Id], 999999) AS [Ord], COUNT(*) AS [Units],
        SUM(CASE WHEN d.[DepartmentKind] = 1 THEN 1 ELSE 0 END) AS [Years],
        SUM(CASE WHEN d.[DepartmentKind] = 2 THEN 1 ELSE 0 END) AS [Classes],
        SUM(CASE WHEN d.[DepartmentKind] IN (0, 3) THEN 1 ELSE 0 END) AS [Groups],
        SUM(CASE WHEN d.[DepartmentKind] = 4 THEN 1 ELSE 0 END) AS [Rooms],
        SUM(ISNULL(ac.[n], 0)) AS [Assets]
    FROM [dbo].[Department] d
    LEFT JOIN [dbo].[OrganizationSection] s ON s.[Id] = d.[SectionId]
    LEFT JOIN (SELECT [DepartmentId], COUNT(*) AS [n] FROM [dbo].[Asset] WHERE [IsActive] = 1 GROUP BY [DepartmentId]) ac ON ac.[DepartmentId] = d.[Id]
    WHERE d.[OrganizationId] = @org
    GROUP BY s.[Code], s.[Id]) x;
SELECT CASE WHEN EXISTS (SELECT 1 FROM @fail) THEN N'FAIL' ELSE N'ALL_PASS' END AS RESULT,
    (SELECT STRING_AGG(CAST([Check] AS NVARCHAR(MAX)), N' | ') FROM @fail) AS failed,
    @org AS organization_id, @kg AS kg_year_id,
    (SELECT COUNT(*) FROM [dbo].[OrganizationSection] WHERE [OrganizationId] = @org) AS sections,
    (SELECT COUNT(*) FROM [dbo].[Asset] WHERE [OrganizationId] = @org AND [IsActive] = 1 AND [DepartmentId] IS NULL) AS company_custody_assets,
    CASE WHEN @delId IS NULL THEN N'n/a' ELSE ISNULL((SELECT TOP 1 [OldValues] FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.BakRefsCleared'
        AND [EntityId] = CAST(@delId AS NVARCHAR(20)) AND [OrganizationId] = @org ORDER BY [Id] DESC), N'none needed') END AS bak_refs_cleared_by_03b,
    (SELECT ISNULL(SUM([Rows]), 0) FROM @refCounts WHERE [Rows] > 0) AS refs_left_to_deleted_unit,
    @planSummary AS units_by_section, @snap AS snapshot_now;
