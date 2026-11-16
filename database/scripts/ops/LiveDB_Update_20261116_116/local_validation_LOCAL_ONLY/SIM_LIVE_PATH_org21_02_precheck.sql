-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 02_precheck  READ-ONLY.  Variant: SIM_LIVE_PATH_org21
-- Purpose: migration 116 company sections for organization 21 (Nairobi International School).
-- Checks every expected id (Years, units, the unit to delete and its children) BY ID IN THIS COMPANY and stops if
-- the database differs. Plans the section of every unit, counts every reference to the unit that will be deleted
-- (all foreign keys to Department plus the non-FK ...DepartmentId columns; Bak_ snapshot rows are listed separately
-- in bak_refs_to_clear_in_03b, they are cleared by 03b and are not a problem), lists legacy tag-prefix settings and
-- takes the tag / print / requisition snapshot that 03b must keep unchanged.
-- Expected RESULT: READY (or ALREADY_APPLIED). FAIL = stop and send the output.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'02_precheck NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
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
DECLARE @planSummary NVARCHAR(MAX), @snap NVARCHAR(4000), @schema NVARCHAR(40), @sectionsNow INT = 0, @applied INT = 0;
SET @schema = CASE WHEN OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Department', N'SectionId') IS NOT NULL THEN N'present' ELSE N'not yet (03a adds it)' END;
IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NOT NULL
    EXEC sp_executesql N'SELECT @n = COUNT(*) FROM [dbo].[OrganizationSection] WHERE [OrganizationId] = @o', N'@n INT OUTPUT, @o INT', @n = @sectionsNow OUTPUT, @o = @org;
SELECT @applied = COUNT(*) FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.Sections' AND [OrganizationId] = @org;
IF @applied > 0
BEGIN
    SELECT N'ALREADY_APPLIED' AS RESULT, @org AS organization_id, @sectionsNow AS sections_now, @schema AS schema_116;
    RETURN;
END
IF @sectionsNow > 0
    INSERT INTO @problems VALUES (N'This company already has ' + CAST(@sectionsNow AS NVARCHAR(10)) + N' section(s) but no Migration116.Sections audit row');
IF NOT EXISTS (SELECT 1 FROM [dbo].[Organization] WHERE [Id] = @org AND [Name] = @orgName)
    INSERT INTO @problems VALUES (N'Organization ' + CAST(@org AS NVARCHAR(10)) + N' is not ' + @orgName);
INSERT INTO @problems
SELECT N'Year id ' + CAST(y.[Id] AS NVARCHAR(10)) + N' (' + y.[Code] + N') not found in this company as an active Year with that code'
FROM @years y
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Department] d WHERE d.[Id] = y.[Id] AND d.[OrganizationId] = @org AND d.[Code] = y.[Code] AND d.[DepartmentKind] = 1 AND d.[IsActive] = 1);
INSERT INTO @problems
SELECT N'Unit id ' + CAST(u.[Id] AS NVARCHAR(10)) + N' (' + u.[Code] + N') not found in this company with that code'
    + CASE WHEN u.[ExpectedParentId] IS NULL THEN N'' ELSE N' under parent ' + CAST(u.[ExpectedParentId] AS NVARCHAR(10)) END
FROM @units u
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Department] d WHERE d.[Id] = u.[Id] AND d.[OrganizationId] = @org AND d.[Code] = u.[Code]
                  AND (u.[ExpectedParentId] IS NULL OR d.[ParentDepartmentId] = u.[ExpectedParentId]));
IF @kgYearId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @kgYearId AND [OrganizationId] = @org AND [Code] = @kgCode AND [DepartmentKind] = 1)
        INSERT INTO @problems VALUES (N'KG Year id ' + CAST(@kgYearId AS NVARCHAR(10)) + N' not found in this company with code KG');
    SET @kgFound = @kgYearId;
END
ELSE
BEGIN
    SELECT @kgFound = [Id] FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Code] = @kgCode AND [DepartmentKind] = 1;
    IF @kgFound IS NULL AND EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Code] = @kgCode)
        INSERT INTO @problems VALUES (N'Code KG is already used by a unit that is not a Year; cannot create the KG Year');
END
IF @delId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Code] = @delCode AND [Name] = @delName
                   AND [DepartmentKind] = 1 AND [ParentDepartmentId] IS NULL)
        INSERT INTO @problems VALUES (N'Unit to delete: id ' + CAST(@delId AS NVARCHAR(10)) + N' is not ' + @delName + N' (' + @delCode + N', a top-level Year) of this company');
    INSERT INTO @problems
    SELECT N'Child ' + CAST(c.[Id] AS NVARCHAR(10)) + N' (' + c.[Code] + N') is not under unit ' + CAST(@delId AS NVARCHAR(10)) + N' in this company'
    FROM @delChildren c
    WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Department] d WHERE d.[Id] = c.[Id] AND d.[OrganizationId] = @org AND d.[Code] = c.[Code] AND d.[ParentDepartmentId] = @delId);
    INSERT INTO @problems
    SELECT N'Unexpected child ' + CAST(d.[Id] AS NVARCHAR(10)) + N' (' + d.[Code] + N') under unit ' + CAST(@delId AS NVARCHAR(10))
    FROM [dbo].[Department] d
    WHERE d.[ParentDepartmentId] = @delId AND NOT EXISTS (SELECT 1 FROM @delChildren c WHERE c.[Id] = d.[Id]);
    IF EXISTS (SELECT 1 FROM [dbo].[DepartmentApprovalStage] WHERE [DepartmentId] = @delId)
       AND EXISTS (SELECT 1 FROM [dbo].[DepartmentApprovalStage] WHERE [DepartmentId] = @kgFound)
        INSERT INTO @problems VALUES (N'Both the unit to delete and the KG Year have approval stages; merge them by hand first');
END
-- Year / homeroom renames must not collide with an existing name in the company.
INSERT INTO @problems
SELECT N'Rename collision: ' + d.[Name] + N' would become an existing name'
FROM [dbo].[Department] d
WHERE d.[OrganizationId] = @org AND d.[DepartmentKind] IN (1, 3)
  AND (d.[Name] LIKE N'Grade [0-9]' OR d.[Name] LIKE N'Grade [0-9][0-9]' OR d.[Name] LIKE N'Grade [0-9] homerooms' OR d.[Name] LIKE N'Grade [0-9][0-9] homerooms')
  AND EXISTS (SELECT 1 FROM [dbo].[Department] x WHERE x.[OrganizationId] = @org AND x.[Id] <> d.[Id] AND x.[Name] = N'Year ' + SUBSTRING(d.[Name], 7, 400));
DELETE FROM @planRaw;
DELETE FROM @plan;
WITH seeds AS (
    SELECT d.[Id], y.[SectionCode], CAST(N'Year' AS NVARCHAR(40)) AS [Source]
    FROM [dbo].[Department] d JOIN @years y ON y.[Id] = d.[Id] WHERE d.[OrganizationId] = @org
    UNION ALL
    SELECT d.[Id], y.[SectionCode], CAST(N'Year homerooms' AS NVARCHAR(40))
    FROM [dbo].[Department] d JOIN @years y
      ON d.[Name] IN (N'Grade ' + CAST(y.[YearNo] AS NVARCHAR(5)) + N' homerooms', N'Year ' + CAST(y.[YearNo] AS NVARCHAR(5)) + N' homerooms')
    WHERE d.[OrganizationId] = @org AND d.[DepartmentKind] = 3
    UNION ALL
    SELECT d.[Id], N'KG', CAST(N'KG homerooms' AS NVARCHAR(40))
    FROM [dbo].[Department] d WHERE d.[OrganizationId] = @org AND d.[DepartmentKind] = 3 AND d.[Name] = N'KG homerooms'
    UNION ALL
    SELECT d.[Id], u.[SectionCode], CAST(N'Unit by id' AS NVARCHAR(40))
    FROM [dbo].[Department] d JOIN @units u ON u.[Id] = d.[Id] WHERE d.[OrganizationId] = @org
    UNION ALL
    SELECT d.[Id], N'KG', CAST(N'KG Year' AS NVARCHAR(40))
    FROM [dbo].[Department] d WHERE d.[Id] = @kgFound AND d.[OrganizationId] = @org
    UNION ALL
    SELECT d.[Id], N'KG', CAST(N'KG class (moved)' AS NVARCHAR(40))
    FROM [dbo].[Department] d WHERE @delId IS NOT NULL AND d.[ParentDepartmentId] = @delId AND d.[OrganizationId] = @org
), tree AS (
    SELECT [Id], [SectionCode], [Source], 0 AS [Depth] FROM seeds
    UNION ALL
    SELECT c.[Id], t.[SectionCode], t.[Source], t.[Depth] + 1
    FROM [dbo].[Department] c JOIN tree t ON c.[ParentDepartmentId] = t.[Id]
    WHERE c.[OrganizationId] = @org AND c.[Id] <> ISNULL(@delId, -1) AND t.[Depth] < 12
)
INSERT INTO @planRaw ([DeptId], [SectionCode], [Source]) SELECT t.[Id], t.[SectionCode], t.[Source] FROM tree t JOIN [dbo].[Department] d ON d.[Id] = t.[Id] WHERE NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]);
INSERT INTO @problems
SELECT N'Unit ' + CAST([DeptId] AS NVARCHAR(10)) + N' falls in two sections' FROM @planRaw GROUP BY [DeptId] HAVING COUNT(DISTINCT [SectionCode]) > 1;
INSERT INTO @plan ([DeptId], [SectionCode], [Source]) SELECT [DeptId], MIN([SectionCode]), MIN([Source]) FROM @planRaw GROUP BY [DeptId];
-- Every unit the old build had in Prep (1) or KG (2) must be mapped (or be the unit that is deleted).
INSERT INTO @problems
SELECT N'Old Prep/KG unit ' + CAST(d.[Id] AS NVARCHAR(10)) + N' (' + d.[Name] + N') is not mapped to a section'
FROM [dbo].[Department] d
WHERE d.[OrganizationId] = @org AND d.[Section] IN (1, 2) AND d.[Id] <> ISNULL(@delId, -1)
  AND NOT EXISTS (SELECT 1 FROM @plan p WHERE p.[DeptId] = d.[Id]);
SELECT @planSummary = STRING_AGG(CAST(x.[SectionCode] + N'=' + CAST(x.[Units] AS NVARCHAR(10)) + N' (Years ' + CAST(x.[Years] AS NVARCHAR(10))
        + N', classes ' + CAST(x.[Classes] AS NVARCHAR(10)) + N', groups ' + CAST(x.[Groups] AS NVARCHAR(10)) + N', rooms ' + CAST(x.[Rooms] AS NVARCHAR(10))
        + N', assets ' + CAST(x.[Assets] AS NVARCHAR(10)) + N')' AS NVARCHAR(MAX)), N'; ') WITHIN GROUP (ORDER BY x.[SectionCode])
FROM (
    SELECT p.[SectionCode], COUNT(*) AS [Units],
        SUM(CASE WHEN d.[DepartmentKind] = 1 THEN 1 ELSE 0 END) AS [Years],
        SUM(CASE WHEN d.[DepartmentKind] = 2 THEN 1 ELSE 0 END) AS [Classes],
        SUM(CASE WHEN d.[DepartmentKind] IN (0, 3) THEN 1 ELSE 0 END) AS [Groups],
        SUM(CASE WHEN d.[DepartmentKind] = 4 THEN 1 ELSE 0 END) AS [Rooms],
        SUM(ISNULL(ac.[n], 0)) AS [Assets]
    FROM @plan p JOIN [dbo].[Department] d ON d.[Id] = p.[DeptId]
    LEFT JOIN (SELECT [DepartmentId], COUNT(*) AS [n] FROM [dbo].[Asset] WHERE [IsActive] = 1 GROUP BY [DepartmentId]) ac ON ac.[DepartmentId] = d.[Id]
    GROUP BY p.[SectionCode]) x;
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
SET @bakRefs = (SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ')
    FROM @refCounts WHERE [Rows] > 0 AND [ColumnRef] LIKE N'Bak[_]%');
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
DECLARE @renames INT = (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = @org AND (
    ([DepartmentKind] = 1 AND ([Name] LIKE N'Grade [0-9]' OR [Name] LIKE N'Grade [0-9][0-9]'))
    OR ([DepartmentKind] = 3 AND ([Name] LIKE N'Grade [0-9] homerooms' OR [Name] LIKE N'Grade [0-9][0-9] homerooms'))));
DECLARE @gradeRooms INT = (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [DepartmentKind] IN (2, 4) AND [Name] LIKE N'Grade [0-9]%');
DECLARE @legacy NVARCHAR(MAX) = (SELECT STRING_AGG(CAST([SettingKey] + N'=' + ISNULL([SettingValue], N'') AS NVARCHAR(MAX)), N'; ')
    FROM [dbo].[SystemSetting] WHERE [OrganizationId] = @org AND [SettingKey] LIKE N'AssetTag.Prefix.Section.%' AND [IsActive] = 1);
DECLARE @oldHeads INT = (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = @org
    AND ([PrepHeadUserId] IS NOT NULL OR [SeniorHeadUserId] IS NOT NULL OR [KgHeadUserId] IS NOT NULL));
DECLARE @backupRecent NVARCHAR(3) = CASE WHEN EXISTS (
    SELECT 1 FROM msdb.dbo.backupset bs JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
    WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1 AND bs.[is_damaged] = 0
      AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE()) AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak')
    THEN N'yes' ELSE N'no' END;
SELECT
    CASE WHEN EXISTS (SELECT 1 FROM @problems) THEN N'FAIL' ELSE N'READY' END AS RESULT,
    (SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems) AS problems,
    @org AS organization_id,
    @schema AS schema_116,
    (SELECT COUNT(*) FROM @years) AS years_expected,
    (SELECT COUNT(*) FROM @units) AS units_by_id_expected,
    CASE WHEN @kgYearId IS NOT NULL THEN N'use id ' + CAST(@kgYearId AS NVARCHAR(10))
         WHEN @kgFound IS NOT NULL THEN N'use existing KG Year id ' + CAST(@kgFound AS NVARCHAR(10))
         ELSE N'create a new KG Year (code KG)' END AS kg_year,
    CASE WHEN @delId IS NULL THEN N'none' ELSE CAST(@delId AS NVARCHAR(10)) + N' ' + @delName + N' (' + @delCode + N') with '
        + CAST((SELECT COUNT(*) FROM [dbo].[Department] WHERE [ParentDepartmentId] = @delId) AS NVARCHAR(10)) + N' children' END AS unit_to_delete,
    (SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ') FROM @refCounts WHERE [Rows] > 0 AND [ColumnRef] NOT LIKE N'Bak[_]%') AS references_to_move,
    CASE WHEN @delId IS NULL THEN N'n/a (no unit to delete)' ELSE ISNULL(@bakRefs, N'none') END AS bak_refs_to_clear_in_03b,
    @planSummary AS planned_sections,
    (SELECT COUNT(*) FROM [dbo].[Department] d WHERE d.[OrganizationId] = @org AND d.[Id] <> ISNULL(@delId, -1)
        AND NOT EXISTS (SELECT 1 FROM @plan p WHERE p.[DeptId] = d.[Id])) AS school_wide_units,
    @renames AS year_names_to_rename,
    @gradeRooms AS grade_named_rooms_left_as_is,
    ISNULL(@legacy, N'none') AS legacy_prefix_settings,
    @oldHeads AS units_with_old_heads,
    @backupRecent AS backup_recent,
    @snap AS snapshot;
