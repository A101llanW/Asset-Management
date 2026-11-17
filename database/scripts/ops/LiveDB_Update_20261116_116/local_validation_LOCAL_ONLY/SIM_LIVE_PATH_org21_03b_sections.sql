-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 03b_sections_data  CHANGE (one transaction, XACT_ABORT).  Variant: SIM_LIVE_PATH_org21
-- Purpose: migration 116 company sections for organization 21 (Nairobi International School). Needs 03a (116 schema) first.
-- Refuses unless: the 116 schema is present, a verified COPY_ONLY pre_116 backup finished in the last 2 hours,
-- the company has no sections yet, and every 02_precheck check passes again here (same checks, same ids).
-- Does, in one transaction:
--   1. Sections: KG, Prep, Middle School, Senior School (sub-groups O levels, A levels). Legacy
--      AssetTag.Prefix.Section.KG / .Prep / .Senior values (if set for this company) become the TagPrefix.
--      Heads, deputies and flags stay empty / off (head-only); Allan sets them on Settings > Sections.
--   2. KG Year: the given id, else the company's Year with code KG, else a new one (copy of the deleted unit's settings).
--   3. Unit to delete (if any): every reference (all FKs to Department + non-FK ...DepartmentId columns, which
--      also moves its child classes) is repointed to the KG Year; THROW if any reference remains; then it is deleted.
--      Only AuditLog history is ignored (it keeps its old rows for the unit). Bak_ snapshot rows that point at the unit
--      are never repointed: step 3a clears them first (Allan 2026-11-16 12:59 EAT): a nullable column is set to NULL,
--      a NOT NULL column has only those rows deleted; counts per table are returned and logged in AuditLog
--      (Migration116.BakRefsCleared); a count that differs from the precount THROWs. Recovery: the step 01 backup.
--   4. Department.SectionId by plan (Years + their units, Year N homerooms groups, KG, units by id); the rest stay
--      school-wide (NULL): Bursary, Transport, Admin, shared rooms.
--   5. Stored names: Grade N -> Year N, Grade N homerooms -> Year N homerooms, Grade N container -> Year N container,
--      "under Grade N" -> "under Year N". Codes are not changed.
--   6. The two Section Head stage roles (not placed in any approval flow; that is done on the approval setup).
--   7. AuditLog row Migration116.Sections with the snapshot; THROW if assets, tags, print history or open
--      requisitions changed.
-- Expected RESULT: SECTIONS_116_OK with counts (or ALREADY_APPLIED).
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'03b NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL OR COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
BEGIN
    RAISERROR(N'03b NOT RUN: run 03a (116 schema) first.', 16, 1);
    RETURN;
END
IF NOT EXISTS (
    SELECT 1 FROM msdb.dbo.backupset bs
    JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
    WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1
      AND bs.[is_damaged] = 0 AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
      AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak')
BEGIN
    RAISERROR(N'03b NOT RUN: no verified COPY_ONLY pre_116 backup of this database finished in the last 2 hours. Run 01_backup and 01b_backup_check first.', 16, 1);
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
DECLARE @planSummary NVARCHAR(MAX), @snapBefore NVARCHAR(4000), @snapAfter NVARCHAR(4000), @now DATETIME = GETUTCDATE();
DECLARE @actor NVARCHAR(256) = LEFT(N'migration116:' + SUSER_SNAME(), 256);
DECLARE @createdKg INT = 0, @moved INT = 0, @deleted INT = 0, @assigned INT = 0, @renamed INT = 0, @roles INT = 0, @refsMoved INT = 0;
DECLARE @bakNulled INT = 0, @bakDeleted INT = 0, @bakSummary NVARCHAR(MAX) = NULL, @bakSql NVARCHAR(MAX) = NULL;
DECLARE @bakCleared TABLE ([ColumnRef] NVARCHAR(300) NOT NULL, [Action] NVARCHAR(20) NOT NULL, [Rows] INT NOT NULL);
IF EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.Sections' AND [OrganizationId] = @org)
BEGIN
    SELECT N'ALREADY_APPLIED' AS RESULT, @org AS organization_id;
    RETURN;
END
IF EXISTS (SELECT 1 FROM [dbo].[OrganizationSection] WHERE [OrganizationId] = @org)
BEGIN
    RAISERROR(N'03b NOT RUN: this company already has sections.', 16, 1);
    RETURN;
END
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
IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    DECLARE @p NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems), 2000);
    RAISERROR(N'03b NOT RUN: precheck problems: %s', 16, 1, @p);
    RETURN;
END
SELECT @snapBefore = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @snapBefore = @snapBefore + N';OrgAssets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';OrgTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[Asset] WHERE [OrganizationId] = @org;
SELECT @snapBefore = @snapBefore + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @snapBefore = @snapBefore + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @snapBefore = @snapBefore + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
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
SET @bakRefs = (SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ')
    FROM @refCounts WHERE [Rows] > 0 AND [ColumnRef] LIKE N'Bak[_]%');
IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    DECLARE @pb NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems), 2000);
    RAISERROR(N'03b NOT RUN: %s', 16, 1, @pb);
    RETURN;
END

BEGIN TRANSACTION;

-- 1. Sections (top level, then sub-groups).
INSERT INTO [dbo].[OrganizationSection] ([OrganizationId], [ParentSectionId], [Code], [Name], [DisplayOrder], [TagPrefix], [CreatedAt], [IsActive])
SELECT @org, NULL, s.[Code], s.[Name], s.[DisplayOrder],
    (SELECT TOP 1 NULLIF(LTRIM(RTRIM(ss.[SettingValue])), N'') FROM [dbo].[SystemSetting] ss
     WHERE ss.[OrganizationId] = @org AND ss.[SettingKey] = s.[LegacyPrefixKey] AND ss.[IsActive] = 1 ORDER BY ss.[Id] DESC),
    @now, 1
FROM @sections s WHERE s.[ParentCode] IS NULL;
INSERT INTO [dbo].[OrganizationSection] ([OrganizationId], [ParentSectionId], [Code], [Name], [DisplayOrder], [TagPrefix], [CreatedAt], [IsActive])
SELECT @org, p.[Id], s.[Code], s.[Name], s.[DisplayOrder], NULL, @now, 1
FROM @sections s JOIN [dbo].[OrganizationSection] p ON p.[OrganizationId] = @org AND p.[Code] = s.[ParentCode]
WHERE s.[ParentCode] IS NOT NULL;
IF (SELECT COUNT(*) FROM [dbo].[OrganizationSection] WHERE [OrganizationId] = @org) <> (SELECT COUNT(*) FROM @sections)
    THROW 51161, N'03b: not every section was created.', 1;

-- 2. KG Year.
IF @kgFound IS NULL
BEGIN
    DECLARE @cols NVARCHAR(MAX) = (SELECT STRING_AGG(CAST(QUOTENAME(c.[name]) AS NVARCHAR(MAX)), N', ')
        FROM sys.columns c
        WHERE c.[object_id] = OBJECT_ID(N'dbo.Department') AND c.[is_identity] = 0 AND c.[is_computed] = 0
          AND TYPE_NAME(c.[system_type_id]) NOT IN (N'timestamp')
          AND c.[name] NOT IN (N'Name', N'Code', N'Description', N'CreatedAt', N'UpdatedAt', N'SortOrder', N'SectionId',
                               N'ParentDepartmentId', N'Section', N'AssetTagPrefix', N'DepartmentKind', N'OrganizationId', N'IsActive'));
    DECLARE @insertKg NVARCHAR(MAX) =
        N'INSERT INTO [dbo].[Department] (' + @cols + N', [Name], [Code], [Description], [CreatedAt], [SortOrder], [ParentDepartmentId], [DepartmentKind], [OrganizationId], [IsActive]'
        + CASE WHEN COL_LENGTH(N'dbo.Department', N'Section') IS NOT NULL THEN N', [Section]' ELSE N'' END
        + N') SELECT ' + @cols + N', N''KG'', @code, N''Year KG container'', @now, 0, NULL, 1, @org, 1'
        + CASE WHEN COL_LENGTH(N'dbo.Department', N'Section') IS NOT NULL THEN N', 2' ELSE N'' END
        + N' FROM [dbo].[Department] WHERE [Id] = @src AND [OrganizationId] = @org';
    IF @delId IS NULL
        THROW 51162, N'03b: no KG Year and no unit to copy its settings from.', 1;
    EXEC sp_executesql @insertKg, N'@code NVARCHAR(80), @now DATETIME, @org INT, @src INT', @code = @kgCode, @now = @now, @org = @org, @src = @delId;
    SELECT @kgFound = [Id] FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Code] = @kgCode AND [DepartmentKind] = 1;
    IF @kgFound IS NULL
        THROW 51163, N'03b: the KG Year was not created.', 1;
    SET @createdKg = 1;
    INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
    VALUES (@actor, N'Departments.Create', N'Department', CAST(@kgFound AS NVARCHAR(20)), NULL, N'KG;Code=KG;Kind=Year;Reason=migration 116 (KG is its own section)', @now, @now, 1, @org);
END

-- 3. Unit to delete: clear its Bak_ snapshot rows (3a), repoint every other reference to the KG Year, prove none
--    remain, delete it.
IF @delId IS NOT NULL
BEGIN
    -- Only the configured unit of THIS company (live: NIS org 21 'Prep' G00, top-level Year): never anything else
    -- (for example the local Test-WF class 1614 'ZZ-QA3-Class-1Q').
    IF NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Code] = @delCode AND [Name] = @delName
                   AND [DepartmentKind] = 1 AND [ParentDepartmentId] IS NULL)
        THROW 51170, N'03b: the unit to delete is not the expected unit of this company (nothing kept).', 1;
    -- 3a. Bak_ snapshot rows that point at the unit (only columns the precount found; nullable updates run first).
    SET @bakSql = (SELECT STRING_AGG(CAST(
        CASE WHEN rc.[Nullable] = 1
             THEN N'UPDATE ' + QUOTENAME(rc.[SchemaName]) + N'.' + QUOTENAME(rc.[TableName]) + N' SET ' + QUOTENAME(rc.[ColumnName])
                  + N' = NULL WHERE ' + QUOTENAME(rc.[ColumnName]) + N' = @old; SELECT N''' + REPLACE(rc.[TableName] + N'.' + rc.[ColumnName], N'''', N'''''') + N''', N''set NULL'', @@ROWCOUNT;'
             ELSE N'DELETE FROM ' + QUOTENAME(rc.[SchemaName]) + N'.' + QUOTENAME(rc.[TableName])
                  + N' WHERE ' + QUOTENAME(rc.[ColumnName]) + N' = @old; SELECT N''' + REPLACE(rc.[TableName] + N'.' + rc.[ColumnName], N'''', N'''''') + N''', N''rows deleted'', @@ROWCOUNT;' END
        AS NVARCHAR(MAX)), N' ') WITHIN GROUP (ORDER BY rc.[Nullable] DESC, rc.[TableName], rc.[ColumnName])
        FROM @refCols rc JOIN @refCounts n ON n.[ColumnRef] = rc.[TableName] + N'.' + rc.[ColumnName]
        WHERE rc.[Snapshot] = 1 AND n.[Rows] > 0);
    IF @bakSql IS NOT NULL
    BEGIN
        INSERT INTO @bakCleared ([ColumnRef], [Action], [Rows]) EXEC sp_executesql @bakSql, N'@old INT', @old = @delId;
        IF EXISTS (SELECT 1 FROM @refCounts n LEFT JOIN @bakCleared b ON b.[ColumnRef] = n.[ColumnRef]
                   WHERE n.[ColumnRef] LIKE N'Bak[_]%' AND n.[Rows] > 0 AND ISNULL(b.[Rows], -1) <> n.[Rows])
            THROW 51169, N'03b: Bak_ rows cleared differ from the precount (nothing kept).', 1;
        SELECT @bakNulled = ISNULL(SUM(CASE WHEN [Action] = N'set NULL' THEN [Rows] ELSE 0 END), 0),
               @bakDeleted = ISNULL(SUM(CASE WHEN [Action] = N'rows deleted' THEN [Rows] ELSE 0 END), 0),
               @bakSummary = STRING_AGG(CAST([ColumnRef] + N' ' + [Action] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ') WITHIN GROUP (ORDER BY [ColumnRef])
        FROM @bakCleared;
        INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
        VALUES (@actor, N'Migration116.BakRefsCleared', N'Department', CAST(@delId AS NVARCHAR(20)), @bakSummary,
            N'SetNull=' + CAST(@bakNulled AS NVARCHAR(20)) + N';Deleted=' + CAST(@bakDeleted AS NVARCHAR(20)) + N';Reason=migration 116 (Bak_ snapshot rows that pointed at the deleted unit; recovery = the pre_116 backup)', @now, @now, 1, @org);
    END
    DECLARE @repoint NVARCHAR(MAX) = (SELECT STRING_AGG(CAST(N'UPDATE ' + QUOTENAME([SchemaName]) + N'.' + QUOTENAME([TableName]) + N' SET ' + QUOTENAME([ColumnName])
        + N' = @new WHERE ' + QUOTENAME([ColumnName]) + N' = @old; SET @n = @n + @@ROWCOUNT;' AS NVARCHAR(MAX)), N' ') FROM @refCols WHERE [Snapshot] = 0);
    EXEC sp_executesql @repoint, N'@new INT, @old INT, @n INT OUTPUT', @new = @kgFound, @old = @delId, @n = @refsMoved OUTPUT;
    SELECT @moved = COUNT(*) FROM [dbo].[Department] d JOIN @delChildren c ON c.[Id] = d.[Id] WHERE d.[ParentDepartmentId] = @kgFound;
    UPDATE d SET d.[UpdatedAt] = @now FROM [dbo].[Department] d JOIN @delChildren c ON c.[Id] = d.[Id];
    INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
    SELECT @actor, N'Departments.Edit', N'Department', CAST(c.[Id] AS NVARCHAR(20)), N'ParentDepartmentId=' + CAST(@delId AS NVARCHAR(20)),
        N'ParentDepartmentId=' + CAST(@kgFound AS NVARCHAR(20)) + N';Reason=migration 116 (KG classes moved to the KG Year)', @now, @now, 1, @org
    FROM @delChildren c;
DELETE FROM @refCounts;
    SELECT @refSql = STRING_AGG(CAST(N'SELECT N''' + [TableName] + N'.' + [ColumnName] + N''', COUNT(*) FROM '
        + QUOTENAME([SchemaName]) + N'.' + QUOTENAME([TableName]) + N' WHERE ' + QUOTENAME([ColumnName]) + N' = @id' AS NVARCHAR(MAX)), N' UNION ALL ')
    FROM @refCols;
    IF @refSql IS NOT NULL AND @delId IS NOT NULL
        INSERT INTO @refCounts ([ColumnRef], [Rows]) EXEC sp_executesql @refSql, N'@id INT', @id = @delId;
    IF EXISTS (SELECT 1 FROM @refCounts WHERE [Rows] > 0)
    BEGIN
        DECLARE @left NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ') FROM @refCounts WHERE [Rows] > 0), 2000);
        DECLARE @msg NVARCHAR(2048) = N'03b: references to the unit to delete remain: ' + @left;
        THROW 51164, @msg, 1;
    END
    DELETE FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Code] = @delCode;
    SET @deleted = @@ROWCOUNT;
    IF @deleted <> 1
        THROW 51165, N'03b: the unit to delete was not deleted exactly once.', 1;
    INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
    VALUES (@actor, N'Departments.Delete', N'Department', CAST(@delId AS NVARCHAR(20)), @delName + N';Code=' + @delCode,
        N'Deleted by migration 116; ' + CAST(@refsMoved AS NVARCHAR(20)) + N' reference(s) moved to KG Year ' + CAST(@kgFound AS NVARCHAR(20)), @now, @now, 1, @org);
END

-- 4. Sections on units (plan re-computed now that the KG Year exists and the classes moved).
DELETE FROM @problems;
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
IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    DECLARE @p2 NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems), 2000);
    DECLARE @msg2 NVARCHAR(2048) = N'03b: plan problems: ' + @p2;
    THROW 51166, @msg2, 1;
END
UPDATE d SET d.[SectionId] = s.[Id], d.[UpdatedAt] = @now
FROM [dbo].[Department] d
JOIN @plan p ON p.[DeptId] = d.[Id]
JOIN [dbo].[OrganizationSection] s ON s.[OrganizationId] = @org AND s.[Code] = p.[SectionCode]
WHERE d.[OrganizationId] = @org;
SET @assigned = @@ROWCOUNT;
IF @assigned <> (SELECT COUNT(*) FROM @plan)
    THROW 51167, N'03b: not every planned unit got its section.', 1;
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
SELECT @actor, N'Departments.Section', N'Department', CAST(p.[DeptId] AS NVARCHAR(20)), N'SectionId=null',
    N'SectionId=' + CAST(s.[Id] AS NVARCHAR(20)) + N';Section=' + s.[Name] + N';Reason=migration 116 (' + p.[Source] + N')', @now, @now, 1, @org
FROM @plan p JOIN [dbo].[OrganizationSection] s ON s.[OrganizationId] = @org AND s.[Code] = p.[SectionCode];

-- 5. Stored Grade names -> Year (codes unchanged). Never the kept Test-WF QA units (@keep: 1613 and its children).
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
SELECT @actor, N'Departments.Edit', N'Department', CAST(d.[Id] AS NVARCHAR(20)), N'Name=' + d.[Name], N'Name=Year ' + SUBSTRING(d.[Name], 7, 400) + N';Reason=migration 116 (no Grade in the UI)', @now, @now, 1, @org
FROM [dbo].[Department] d
WHERE d.[OrganizationId] = @org AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]) AND (
    (d.[DepartmentKind] = 1 AND (d.[Name] LIKE N'Grade [0-9]' OR d.[Name] LIKE N'Grade [0-9][0-9]'))
    OR (d.[DepartmentKind] = 3 AND (d.[Name] LIKE N'Grade [0-9] homerooms' OR d.[Name] LIKE N'Grade [0-9][0-9] homerooms')));
UPDATE [dbo].[Department] SET [Name] = N'Year ' + SUBSTRING([Name], 7, 400), [UpdatedAt] = @now
WHERE [OrganizationId] = @org AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = [dbo].[Department].[Id] AND k.[OrganizationId] = [dbo].[Department].[OrganizationId] AND k.[Name] = [dbo].[Department].[Name]) AND (
    ([DepartmentKind] = 1 AND ([Name] LIKE N'Grade [0-9]' OR [Name] LIKE N'Grade [0-9][0-9]'))
    OR ([DepartmentKind] = 3 AND ([Name] LIKE N'Grade [0-9] homerooms' OR [Name] LIKE N'Grade [0-9][0-9] homerooms')));
SET @renamed = @@ROWCOUNT;
UPDATE [dbo].[Department] SET [Description] = N'Year ' + SUBSTRING([Description], 7, 1000)
WHERE [OrganizationId] = @org AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = [dbo].[Department].[Id] AND k.[OrganizationId] = [dbo].[Department].[OrganizationId] AND k.[Name] = [dbo].[Department].[Name]) AND ([Description] LIKE N'Grade [0-9] container' OR [Description] LIKE N'Grade [0-9][0-9] container');
UPDATE [dbo].[Department] SET [Description] = REPLACE([Description], N'under Grade ', N'under Year ')
WHERE [OrganizationId] = @org AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = [dbo].[Department].[Id] AND k.[OrganizationId] = [dbo].[Department].[OrganizationId] AND k.[Name] = [dbo].[Department].[Name]) AND [Description] LIKE N'%under Grade [0-9]%';

-- 6. Section Head stage roles (picked on the approval setup; never assigned to users).
INSERT INTO [dbo].[Roles] ([Name], [Description], [IsSystemRole], [CreatedAt], [IsActive], [OrganizationId], [DepartmentId])
SELECT r.[Name], r.[Description], 0, @now, 1, @org, NULL
FROM (VALUES
    (N'Section Head', N'Approval stage: the section head (or permitted deputy) of the request''s unit. Room / unit requests only. Do not assign to users.'),
    (N'Section Head (incl. person requests)', N'Approval stage: the section head (or permitted deputy) of the request''s unit, also for requests raised for a person. Do not assign to users.')
) r ([Name], [Description])
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[Roles] x WHERE x.[OrganizationId] = @org AND x.[Name] = r.[Name]);
SET @roles = @@ROWCOUNT;

-- 7. Snapshot must be unchanged; audit row.
SELECT @snapAfter = N'Assets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';TagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
    + N';TagChars=' + CAST(ISNULL(SUM(CAST(LEN([AssetTag]) AS BIGINT)), 0) AS NVARCHAR(30))
FROM [dbo].[Asset];
SELECT @snapAfter = @snapAfter + N';OrgAssets=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';OrgTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([Id], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[Asset] WHERE [OrganizationId] = @org;
SELECT @snapAfter = @snapAfter + N';PrintItems=' + CAST(COUNT(*) AS NVARCHAR(20))
    + N';PrintCount=' + CAST(ISNULL(SUM(CAST([PrintCount] AS BIGINT)), 0) AS NVARCHAR(30))
    + N';PrintTagChecksum=' + CAST(ISNULL(CHECKSUM_AGG(BINARY_CHECKSUM([AssetId], [AssetTag])), 0) AS NVARCHAR(20))
FROM [dbo].[LabelPrintBatchItem];
SELECT @snapAfter = @snapAfter + N';PrintBatches=' + CAST(COUNT(*) AS NVARCHAR(20)) FROM [dbo].[LabelPrintBatch];
SELECT @snapAfter = @snapAfter + N';OpenRequisitions=' + CAST(COUNT(*) AS NVARCHAR(20))
FROM [dbo].[PurchaseRequest] WHERE [IsActive] = 1 AND [ApprovalStatus] = 1;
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
IF @snapAfter <> @snapBefore
BEGIN
    DECLARE @msg3 NVARCHAR(2048) = N'03b: snapshot changed (before ' + @snapBefore + N' / after ' + @snapAfter + N')';
    THROW 51168, @msg3, 1;
END
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
VALUES (@actor, N'Migration116.Sections', N'OrganizationSection', CAST(@org AS NVARCHAR(20)), NULL,
    N'Snapshot=' + @snapAfter + N'|KgYear=' + CAST(@kgFound AS NVARCHAR(20)) + N'|Deleted=' + ISNULL(CAST(@delId AS NVARCHAR(20)), N'none') + N'|Plan=' + ISNULL(@planSummary, N''),
    @now, @now, 1, @org);

COMMIT TRANSACTION;

SELECT N'SECTIONS_116_OK' AS RESULT, @org AS organization_id,
    (SELECT COUNT(*) FROM [dbo].[OrganizationSection] WHERE [OrganizationId] = @org) AS sections,
    @kgFound AS kg_year_id, @createdKg AS kg_year_created, @moved AS classes_moved_to_kg, @refsMoved AS references_moved,
    @deleted AS units_deleted, @assigned AS units_given_a_section,
    (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [SectionId] IS NULL) AS units_school_wide,
    @bakNulled AS bak_rows_set_null, @bakDeleted AS bak_rows_deleted, ISNULL(@bakSummary, N'none') AS bak_refs_cleared,
    @renamed AS names_renamed, @roles AS stage_roles_added, @planSummary AS sections_summary, @snapAfter AS snapshot_unchanged;
