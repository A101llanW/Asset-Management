import os, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import HDR, DBGUARD, BACKUPGUARD, SNAPSHOT, REFCOLS, COUNTREFS, check_console

SECTIONS = [
    # code, name, parent, order, legacy prefix setting (copied into TagPrefix when the company had it set)
    ('KG', 'KG', None, 1, 'AssetTag.Prefix.Section.KG'),
    ('PREP', 'Prep', None, 2, 'AssetTag.Prefix.Section.Prep'),
    ('MIDDLE', 'Middle School', None, 3, None),
    ('SENIOR', 'Senior School', None, 4, 'AssetTag.Prefix.Section.Senior'),
    ('OLEVEL', 'O levels', 'SENIOR', 1, None),
    ('ALEVEL', 'A levels', 'SENIOR', 2, None),
]

def year_section(n):
    if 2 <= n <= 6: return 'PREP'
    if 7 <= n <= 9: return 'MIDDLE'
    if n in (10, 11): return 'OLEVEL'
    if n in (12, 13): return 'ALEVEL'
    raise ValueError(n)

NIS_YEARS = [(1550, 2), (1554, 3), (1558, 4), (1562, 5), (1566, 6), (1569, 7), (1574, 8), (1578, 9), (1533, 10), (1536, 11), (1541, 12), (1545, 13)]
TESTWF_YEARS = [(1465, 2), (1469, 3), (1473, 4), (1477, 5), (1481, 6), (305, 7), (2684, 8), (2685, 9), (2686, 10), (2687, 11), (300, 12), (2688, 13)]
LIVE_PREP_ROOMS = [  # id, code, expected parent  (prep_rows_live.txt, live read-only list 2026-11-16 10:33 EAT)
    (1582, 'DINING-PREPLUNCHA', 1502), (1583, 'ENTERTAIN-PREPMUSICR', 1496), (1584, 'ENTERTAIN-PREPARTROO', 1496),
    (1585, 'SPORTS-PREPSPORTS', 1503), (1586, 'LS-PREPLEARNI', 1505), (1587, 'COUNSELL-PREPCOUNSE', 1504),
    (1588, 'ADMIN-PREPRECEPT', 1493), (1589, 'ACADEMICS-PREPLIBRAR', 1492), (1590, 'SPORTS-PREPFIELD', 1503),
    (1591, 'IT-PREPICTLAB', 1494)]
LIVE_KG_CLASSES = [(1616, 'GALAXYA'), (1617, 'GALAXYB'), (1618, 'GALAXYC'), (1619, 'JUNGLEA'), (1620, 'JUNGLEB'), (1621, 'FARMA'), (1622, 'FARMB'), (1623, 'RAINBOW')]

VARIANTS = {
    'LIVE_NIS_org21': dict(org=21, orgName='Nairobi International School', years=NIS_YEARS,
        units=[(i, c, p, 'PREP') for (i, c, p) in LIVE_PREP_ROOMS], kgYearId=None,
        delete=dict(id=1614, code='G00', name='Prep', children=LIVE_KG_CLASSES)),
    'LOCAL_NIS_org21': dict(org=21, orgName='Nairobi International School', years=NIS_YEARS,
        units=[], kgYearId=2696, delete=None),
    'LOCAL_TESTWF_org13': dict(org=13, orgName='Test-WF', years=TESTWF_YEARS,
        units=[], kgYearId=2706, delete=None),
    # Scratch-restore simulation of the live 1614 path (rows created by SIM_00_setup on the scratch copy only).
    'SIM_LIVE_PATH_org21': dict(org=21, orgName='Nairobi International School', years=NIS_YEARS,
        units=[(3800 + n, c, p, 'PREP') for n, (i, c, p) in enumerate(LIVE_PREP_ROOMS, 1)] + [(2696, 'KG-OLD', None, 'KG')],
        kgYearId=None,
        delete=dict(id=3814, code='G00', name='Prep', children=[(3815 + n, c) for n, (i, c) in enumerate(LIVE_KG_CLASSES, 1)])),
}

def sq(s):
    return "N'" + s.replace("'", "''") + "'"

def config(v):
    o = []
    o.append('DECLARE @org INT = %d;' % v['org'])
    o.append('DECLARE @orgName NVARCHAR(400) = %s;' % sq(v['orgName']))
    o.append('DECLARE @sections TABLE ([Code] NVARCHAR(20) PRIMARY KEY, [Name] NVARCHAR(100) NOT NULL, [ParentCode] NVARCHAR(20) NULL, [DisplayOrder] INT NOT NULL, [LegacyPrefixKey] NVARCHAR(200) NULL);')
    o.append('INSERT INTO @sections ([Code], [Name], [ParentCode], [DisplayOrder], [LegacyPrefixKey]) VALUES')
    o.append(',\n'.join('    (%s, %s, %s, %d, %s)' % (sq(c), sq(n), sq(p) if p else 'NULL', d, sq(k) if k else 'NULL') for c, n, p, d, k in SECTIONS) + ';')
    o.append('DECLARE @years TABLE ([Id] INT PRIMARY KEY, [Code] NVARCHAR(80) NOT NULL, [YearNo] INT NOT NULL, [SectionCode] NVARCHAR(20) NOT NULL);')
    o.append('INSERT INTO @years ([Id], [Code], [YearNo], [SectionCode]) VALUES')
    o.append(',\n'.join("    (%d, N'G%02d', %d, %s)" % (i, n, n, sq(year_section(n))) for i, n in v['years']) + ';')
    o.append('DECLARE @units TABLE ([Id] INT PRIMARY KEY, [Code] NVARCHAR(80) NOT NULL, [ExpectedParentId] INT NULL, [SectionCode] NVARCHAR(20) NOT NULL);')
    if v['units']:
        o.append('INSERT INTO @units ([Id], [Code], [ExpectedParentId], [SectionCode]) VALUES')
        o.append(',\n'.join('    (%d, %s, %s, %s)' % (i, sq(c), str(p) if p else 'NULL', sq(s)) for i, c, p, s in v['units']) + ';')
    o.append('DECLARE @kgYearId INT = %s;  -- NULL = use the company\'s Year with code KG, or create it (live: there is none)' % (v['kgYearId'] if v['kgYearId'] else 'NULL'))
    o.append("DECLARE @kgCode NVARCHAR(80) = N'KG';")
    d = v['delete']
    o.append('DECLARE @delId INT = %s;' % (d['id'] if d else 'NULL'))
    o.append('DECLARE @delCode NVARCHAR(80) = %s;' % (sq(d['code']) if d else 'NULL'))
    o.append('DECLARE @delName NVARCHAR(400) = %s;' % (sq(d['name']) if d else 'NULL'))
    o.append('DECLARE @delChildren TABLE ([Id] INT PRIMARY KEY, [Code] NVARCHAR(80) NOT NULL);')
    if d:
        o.append('INSERT INTO @delChildren ([Id], [Code]) VALUES ' + ', '.join('(%d, %s)' % (i, sq(c)) for i, c in d['children']) + ';')
    return '\n'.join(o) + '\n'

DECLS = """DECLARE @problems TABLE ([Problem] NVARCHAR(400) NOT NULL);
DECLARE @refCols TABLE ([SchemaName] SYSNAME, [TableName] SYSNAME, [ColumnName] SYSNAME, [Snapshot] BIT NOT NULL, [Nullable] BIT NOT NULL);
DECLARE @refCounts TABLE ([ColumnRef] NVARCHAR(300), [Rows] INT);
DECLARE @refSql NVARCHAR(MAX), @bakRefs NVARCHAR(MAX);
DECLARE @planRaw TABLE ([DeptId] INT NOT NULL, [SectionCode] NVARCHAR(20) NOT NULL, [Source] NVARCHAR(40) NOT NULL);
DECLARE @plan TABLE ([DeptId] INT PRIMARY KEY, [SectionCode] NVARCHAR(20) NOT NULL, [Source] NVARCHAR(40) NOT NULL);
DECLARE @kgFound INT = NULL;
"""

# Read-only checks shared by 02_precheck and 03b (03b refuses on any problem).
VALIDATE = """IF NOT EXISTS (SELECT 1 FROM [dbo].[Organization] WHERE [Id] = @org AND [Name] = @orgName)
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
"""

# Bak_* snapshot rows still pointing at the unit to delete (Allan 2026-11-16 12:59 EAT: OK to clear them so the unit
# can be deleted). Never repointed; 03b clears them inside its transaction (step 3a). 02 only reports them (not a problem).
BAKINFO = """SET @bakRefs = (SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ')
    FROM @refCounts WHERE [Rows] > 0 AND [ColumnRef] LIKE N'Bak[_]%');
"""

PLAN = """DELETE FROM @planRaw;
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
INSERT INTO @planRaw ([DeptId], [SectionCode], [Source]) SELECT [Id], [SectionCode], [Source] FROM tree;
INSERT INTO @problems
SELECT N'Unit ' + CAST([DeptId] AS NVARCHAR(10)) + N' falls in two sections' FROM @planRaw GROUP BY [DeptId] HAVING COUNT(DISTINCT [SectionCode]) > 1;
INSERT INTO @plan ([DeptId], [SectionCode], [Source]) SELECT [DeptId], MIN([SectionCode]), MIN([Source]) FROM @planRaw GROUP BY [DeptId];
-- Every unit the old build had in Prep (1) or KG (2) must be mapped (or be the unit that is deleted).
INSERT INTO @problems
SELECT N'Old Prep/KG unit ' + CAST(d.[Id] AS NVARCHAR(10)) + N' (' + d.[Name] + N') is not mapped to a section'
FROM [dbo].[Department] d
WHERE d.[OrganizationId] = @org AND d.[Section] IN (1, 2) AND d.[Id] <> ISNULL(@delId, -1)
  AND NOT EXISTS (SELECT 1 FROM @plan p WHERE p.[DeptId] = d.[Id]);
"""

PLAN_SUMMARY = """SELECT @planSummary = STRING_AGG(CAST(x.[SectionCode] + N'=' + CAST(x.[Units] AS NVARCHAR(10)) + N' (Years ' + CAST(x.[Years] AS NVARCHAR(10))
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
"""

def precheck(name, v):
    return HDR + """-- 02_precheck  READ-ONLY.  Variant: {NAME}
-- Purpose: migration 116 company sections for organization {ORG} ({ORGNAME}).
-- Checks every expected id (Years, units, the unit to delete and its children) BY ID IN THIS COMPANY and stops if
-- the database differs. Plans the section of every unit, counts every reference to the unit that will be deleted
-- (all foreign keys to Department plus the non-FK ...DepartmentId columns; Bak_ snapshot rows are listed separately
-- in bak_refs_to_clear_in_03b, they are cleared by 03b and are not a problem), lists legacy tag-prefix settings and
-- takes the tag / print / requisition snapshot that 03b must keep unchanged.
-- Expected RESULT: READY (or ALREADY_APPLIED). FAIL = stop and send the output.
SET NOCOUNT ON;
""".replace('{NAME}', name).replace('{ORG}', str(v['org'])).replace('{ORGNAME}', v['orgName']) + DBGUARD.replace('{STEP}', '02_precheck') + config(v) + DECLS + """DECLARE @planSummary NVARCHAR(MAX), @snap NVARCHAR(4000), @schema NVARCHAR(40), @sectionsNow INT = 0, @applied INT = 0;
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
""" + VALIDATE + PLAN + PLAN_SUMMARY + REFCOLS + COUNTREFS.replace('{ID}', 'delId') + BAKINFO + SNAPSHOT.replace('{V}', 'snap') + """DECLARE @renames INT = (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = @org AND (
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
"""

def change(name, v):
    return HDR + """-- 03b_sections_data  CHANGE (one transaction, XACT_ABORT).  Variant: {NAME}
-- Purpose: migration 116 company sections for organization {ORG} ({ORGNAME}). Needs 03a (116 schema) first.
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
""".replace('{NAME}', name).replace('{ORG}', str(v['org'])).replace('{ORGNAME}', v['orgName']) + DBGUARD.replace('{STEP}', '03b') + """IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL OR COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
BEGIN
    RAISERROR(N'03b NOT RUN: run 03a (116 schema) first.', 16, 1);
    RETURN;
END
""" + BACKUPGUARD.replace('{STEP}', '03b') + config(v) + DECLS + """DECLARE @planSummary NVARCHAR(MAX), @snapBefore NVARCHAR(4000), @snapAfter NVARCHAR(4000), @now DATETIME = GETUTCDATE();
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
""" + VALIDATE + PLAN + """IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    DECLARE @p NVARCHAR(2000) = LEFT((SELECT STRING_AGG(CAST([Problem] AS NVARCHAR(MAX)), N' | ') FROM @problems), 2000);
    RAISERROR(N'03b NOT RUN: precheck problems: %s', 16, 1, @p);
    RETURN;
END
""" + SNAPSHOT.replace('{V}', 'snapBefore') + REFCOLS + COUNTREFS.replace('{ID}', 'delId') + BAKINFO + """IF EXISTS (SELECT 1 FROM @problems)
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
""" + COUNTREFS.replace('{ID}', 'delId').replace('\n', '\n    ').rstrip() + """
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
""" + PLAN + """IF EXISTS (SELECT 1 FROM @problems)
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

-- 5. Stored Grade names -> Year (codes unchanged).
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
SELECT @actor, N'Departments.Edit', N'Department', CAST(d.[Id] AS NVARCHAR(20)), N'Name=' + d.[Name], N'Name=Year ' + SUBSTRING(d.[Name], 7, 400) + N';Reason=migration 116 (no Grade in the UI)', @now, @now, 1, @org
FROM [dbo].[Department] d
WHERE d.[OrganizationId] = @org AND (
    (d.[DepartmentKind] = 1 AND (d.[Name] LIKE N'Grade [0-9]' OR d.[Name] LIKE N'Grade [0-9][0-9]'))
    OR (d.[DepartmentKind] = 3 AND (d.[Name] LIKE N'Grade [0-9] homerooms' OR d.[Name] LIKE N'Grade [0-9][0-9] homerooms')));
UPDATE [dbo].[Department] SET [Name] = N'Year ' + SUBSTRING([Name], 7, 400), [UpdatedAt] = @now
WHERE [OrganizationId] = @org AND (
    ([DepartmentKind] = 1 AND ([Name] LIKE N'Grade [0-9]' OR [Name] LIKE N'Grade [0-9][0-9]'))
    OR ([DepartmentKind] = 3 AND ([Name] LIKE N'Grade [0-9] homerooms' OR [Name] LIKE N'Grade [0-9][0-9] homerooms')));
SET @renamed = @@ROWCOUNT;
UPDATE [dbo].[Department] SET [Description] = N'Year ' + SUBSTRING([Description], 7, 1000)
WHERE [OrganizationId] = @org AND ([Description] LIKE N'Grade [0-9] container' OR [Description] LIKE N'Grade [0-9][0-9] container');
UPDATE [dbo].[Department] SET [Description] = REPLACE([Description], N'under Grade ', N'under Year ')
WHERE [OrganizationId] = @org AND [Description] LIKE N'%under Grade [0-9]%';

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
""" + SNAPSHOT.replace('{V}', 'snapAfter') + PLAN_SUMMARY + """IF @snapAfter <> @snapBefore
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
"""

def verify(name, v):
    return HDR + """-- 04_verify  READ-ONLY.  Variant: {NAME}
-- Purpose: migration 116 company sections for organization {ORG} ({ORGNAME}).
-- Expected RESULT: ALL_PASS. Otherwise the failed checks are listed. Run right after 03b (the snapshot check
-- compares assets / tags / print history / open requisitions with the values 03b recorded).
SET NOCOUNT ON;
""".replace('{NAME}', name).replace('{ORG}', str(v['org'])).replace('{ORGNAME}', v['orgName']) + DBGUARD.replace('{STEP}', '04_verify') + """IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL OR COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
BEGIN
    SELECT N'FAIL' AS RESULT, N'116 schema missing' AS failed;
    RETURN;
END
""" + config(v) + DECLS + """DECLARE @planSummary NVARCHAR(MAX), @snap NVARCHAR(4000), @recorded NVARCHAR(MAX), @kg INT;
DECLARE @fail TABLE ([Check] NVARCHAR(400));
SELECT TOP 1 @recorded = [NewValues] FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.Sections' AND [OrganizationId] = @org ORDER BY [Id] DESC;
""" + SNAPSHOT.replace('{V}', 'snap') + REFCOLS + COUNTREFS.replace('{ID}', 'delId') + """SELECT @kg = [Id] FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Code] = @kgCode AND [DepartmentKind] = 1;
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
"""

BACKUP = HDR + """-- 01_backup  COPY_ONLY backup WITH CHECKSUM before migration 116 (company sections).
-- Expected RESULT: BACKUP_OK plus backup_file (and finished_server_time).
-- Folder: SERVERPROPERTY('InstanceDefaultBackupPath') (the default backup folder), fallback the default MSSQL Backup folder.
-- Name: AssetManagementModuleDb_pre_116_yyyyMMdd_HHmmss.bak (server time). Never overwrites (NOINIT; refuses a known path).
-- STOP if any error. Do not continue until 01b_backup_check also says BACKUP_OK.
SET NOCOUNT ON;
""" + DBGUARD.replace('{STEP}', '01_backup') + """DECLARE @folder NVARCHAR(4000) = CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(4000));
IF @folder IS NULL OR LTRIM(RTRIM(@folder)) = N''
    SET @folder = N'C:' + NCHAR(92) + N'Program Files' + NCHAR(92) + N'Microsoft SQL Server' + NCHAR(92) + N'MSSQL15.MSSQLSERVER' + NCHAR(92) + N'MSSQL' + NCHAR(92) + N'Backup';
IF RIGHT(@folder, 1) = NCHAR(92) SET @folder = LEFT(@folder, LEN(@folder) - 1);
DECLARE @stamp NVARCHAR(20) = REPLACE(REPLACE(REPLACE(CONVERT(NVARCHAR(19), GETDATE(), 120), N'-', N''), N':', N''), N' ', N'_');
DECLARE @db SYSNAME = DB_NAME();
DECLARE @file NVARCHAR(4000) = @folder + NCHAR(92) + @db + N'_pre_116_' + @stamp + N'.bak';
IF EXISTS (SELECT 1 FROM msdb.dbo.backupmediafamily WHERE [physical_device_name] = @file)
BEGIN
    RAISERROR(N'01_backup NOT RUN: a backup file with this name already exists (msdb): %s', 16, 1, @file);
    RETURN;
END
DECLARE @exists INT = 0;
BEGIN TRY
    DECLARE @fe TABLE ([file_exists] INT, [is_dir] INT, [parent_exists] INT);
    INSERT INTO @fe EXEC master.dbo.xp_fileexist @file;
    SELECT @exists = [file_exists] FROM @fe;
END TRY
BEGIN CATCH
    SET @exists = 0;
END CATCH
IF @exists = 1
BEGIN
    RAISERROR(N'01_backup NOT RUN: the file already exists: %s', 16, 1, @file);
    RETURN;
END
BACKUP DATABASE @db TO DISK = @file WITH COPY_ONLY, CHECKSUM, NOINIT, NOFORMAT, STATS = 10,
    NAME = N'AMDb COPY_ONLY before 116 sections';
SELECT N'BACKUP_OK' AS RESULT, @db AS [database], @file AS backup_file, GETDATE() AS finished_server_time;
"""

BACKUPCHECK = HDR + """-- 01b_backup_check  READ-ONLY msdb check of the 01_backup file (replaces RESTORE VERIFYONLY, which the console login may not run).
-- Expected RESULT: BACKUP_OK (is_copy_only=1, has_backup_checksums=1, is_damaged=0, finished in the last 2 hours,
-- file name AssetManagementModuleDb_pre_116_*.bak). STOP if RESULT starts with STOP_ or there is no row.
SET NOCOUNT ON;
""" + DBGUARD.replace('{STEP}', '01b_backup_check') + """SELECT TOP 1
    CASE WHEN bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1 AND bs.[is_damaged] = 0
              AND bs.[backup_finish_date] IS NOT NULL AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
              AND bs.[backup_start_date] >= (SELECT d.[create_date] FROM sys.databases d WHERE d.[name] = DB_NAME())
         THEN N'BACKUP_OK'
         WHEN bs.[backup_finish_date] IS NOT NULL AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE()) THEN N'STOP_BACKUP_NOT_VALID'
         WHEN bs.[backup_finish_date] IS NOT NULL THEN N'STOP_OLDER_THAN_2H_RUN_BACKUP_AGAIN'
         ELSE N'STOP_BACKUP_NOT_VALID' END AS RESULT,
    bs.[backup_set_id], bs.[name], bs.[database_name], bs.[backup_start_date], bs.[backup_finish_date],
    bs.[is_copy_only], bs.[has_backup_checksums], bs.[is_damaged],
    CAST(bs.[backup_size] / 1048576.0 AS DECIMAL(10,1)) AS size_mb, bmf.[physical_device_name] AS backup_file
FROM msdb.dbo.backupset bs
JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D'
  AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak'
ORDER BY bs.[backup_finish_date] DESC;
"""

SCHEMA_GUARDED = None  # filled in main

ROLLBACK = HDR + """-- 99_ROLLBACK_116_schema  DO NOT RUN unless Allan decides to undo 116 AND the previous build is live again.
-- The preferred rollback is to RESTORE the 01_backup file with the site stopped (that also undoes everything done
-- after the backup). This script only removes what 116 added: section links, sections, the column,
-- FK, indexes and table, and the history row. It does NOT bring back a deleted unit (for example live 1614) or old
-- names (restore the backup for that).
-- Safety: edit @confirm to N'YES' before running. Expected RESULT: ROLLBACK_116_OK.
SET NOCOUNT ON;
SET XACT_ABORT ON;
""" + DBGUARD.replace('{STEP}', '99_rollback') + """DECLARE @confirm NVARCHAR(10) = N'NO';
IF @confirm <> N'YES'
BEGIN
    RAISERROR(N'99_rollback NOT RUN: set @confirm to YES first (and only after the previous build is live).', 16, 1);
    RETURN;
END
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Department', N'SectionId') IS NOT NULL
    EXEC (N'UPDATE [dbo].[Department] SET [SectionId] = NULL WHERE [SectionId] IS NOT NULL;');
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Department_OrganizationSection')
    ALTER TABLE [dbo].[Department] DROP CONSTRAINT [FK_Department_OrganizationSection];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.Department') AND [name] = N'IX_Department_Org_SectionId')
    DROP INDEX [IX_Department_Org_SectionId] ON [dbo].[Department];
IF COL_LENGTH(N'dbo.Department', N'SectionId') IS NOT NULL
    ALTER TABLE [dbo].[Department] DROP COLUMN [SectionId];
-- The two Section Head stage roles are left in place (no permissions; approval setups may still point at them).
IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NOT NULL
    DROP TABLE [dbo].[OrganizationSection];
DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'116_OrganizationSection.sql';
COMMIT TRANSACTION;
SELECT CASE WHEN OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL AND COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
            THEN N'ROLLBACK_116_OK' ELSE N'ROLLBACK_116_INCOMPLETE' END AS RESULT,
    (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [Name] IN (N'Section Head', N'Section Head (incl. person requests)')) AS stage_roles_left;
"""

SIM_SETUP = HDR + """-- SIM_00_setup  LOCAL SCRATCH COPY ONLY (AssetManagementModuleDb_Scratch116*). NEVER on live, never on the dev DB.
-- Recreates the LIVE shape of org 21 on a scratch restore so the live 1614 path (create KG Year, move 8 KG classes,
-- repoint every reference, delete the old Prep Year) can be exercised end to end:
--   * the existing local KG Year 2696 is recoded KG-OLD (live has no KG Year);
--   * 10 Prep rooms (3801-3810, the live codes and parents), Prep G00 (3814) and its 8 KG classes (3816-3823), all Section=1;
--   * references to 3814: one asset, one role, one user, one approval stage, one requisition target;
--   * Bak_ snapshot rows pointing at 3814 (the live 1614 case Allan approved clearing on 2026-11-16 12:59 EAT): one row each
--     in Bak_SmokeAsset_20261027.DepartmentId and Bak_SmokeDept_20261027.ParentDepartmentId (nullable -> 03b sets NULL)
--     and a copy of the 3814 approval stage in Bak_QALeftovers_20261027_DepartmentApprovalStage (NOT NULL -> 03b deletes it).
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb[_]Scratch116%'
BEGIN
    RAISERROR(N'SIM_00_setup NOT RUN: scratch database only.', 16, 1);
    RETURN;
END
BEGIN TRANSACTION;
UPDATE [dbo].[Department] SET [Code] = N'KG-OLD', [Name] = N'KG old' WHERE [Id] = 2696 AND [OrganizationId] = 21 AND [Code] = N'KG';
SET IDENTITY_INSERT [dbo].[Department] ON;
INSERT INTO [dbo].[Department] ([Id], [Name], [Code], [CreatedAt], [IsActive], [OrganizationId], [ParentDepartmentId], [DepartmentKind], [IsRequisitionTarget], [RequisitionFlowMode], [RoomInheritTarget], [AcademicFlowMode], [UseCustomRequisitionApproval], [Section], [SortOrder])
VALUES
""" + ',\n'.join("    (%d, %s, %s, GETUTCDATE(), 1, 21, %d, 4, 1, 0, 0, 0, 0, 1, NULL)" % (3800 + n, sq('Prep room ' + str(n)), sq(c), p) for n, (i, c, p) in enumerate(LIVE_PREP_ROOMS, 1)) + """,
    (3814, N'Prep', N'G00', GETUTCDATE(), 1, 21, NULL, 1, 1, 0, 0, 0, 0, 1, 0),
""" + ',\n'.join("    (%d, %s, %s, GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL)" % (3815 + n, sq(c.title()), sq(c)) for n, (i, c) in enumerate(LIVE_KG_CLASSES, 1)) + """;
SET IDENTITY_INSERT [dbo].[Department] OFF;
UPDATE TOP (1) [dbo].[Asset] SET [DepartmentId] = 3814 WHERE [OrganizationId] = 21 AND [IsActive] = 1 AND [DepartmentId] IS NOT NULL;
INSERT INTO [dbo].[Roles] ([Name], [Description], [IsSystemRole], [CreatedAt], [IsActive], [OrganizationId], [DepartmentId])
VALUES (N'SIM Prep scoped role', N'scratch simulation', 0, GETUTCDATE(), 1, 21, 3814);
UPDATE TOP (1) [dbo].[Users] SET [DepartmentId] = 3814 WHERE [OrganizationId] = 21 AND [IsActive] = 1;
INSERT INTO [dbo].[DepartmentApprovalStage] ([DepartmentId], [StageNumber], [RoleId], [CreatedAt], [IsActive], [OrganizationId])
SELECT 3814, 1, MIN([Id]), GETUTCDATE(), 1, 21 FROM [dbo].[Roles] WHERE [OrganizationId] = 21;
UPDATE TOP (1) [dbo].[PurchaseRequest] SET [TargetDepartmentId] = 3814 WHERE [OrganizationId] = 21;
IF OBJECT_ID(N'dbo.Bak_SmokeAsset_20261027', N'U') IS NOT NULL
    EXEC (N'UPDATE TOP (1) [dbo].[Bak_SmokeAsset_20261027] SET [DepartmentId] = 3814 WHERE [DepartmentId] IS NOT NULL;');
IF OBJECT_ID(N'dbo.Bak_SmokeDept_20261027', N'U') IS NOT NULL
    EXEC (N'UPDATE TOP (1) [dbo].[Bak_SmokeDept_20261027] SET [ParentDepartmentId] = 3814 WHERE [ParentDepartmentId] IS NOT NULL;');
IF OBJECT_ID(N'dbo.Bak_QALeftovers_20261027_DepartmentApprovalStage', N'U') IS NOT NULL
BEGIN
    DECLARE @bakCols NVARCHAR(MAX) = (SELECT STRING_AGG(CAST(QUOTENAME(b.[name]) AS NVARCHAR(MAX)), N', ')
        FROM sys.columns b JOIN sys.columns s ON s.[object_id] = OBJECT_ID(N'dbo.DepartmentApprovalStage') AND s.[name] = b.[name]
        WHERE b.[object_id] = OBJECT_ID(N'dbo.Bak_QALeftovers_20261027_DepartmentApprovalStage') AND b.[is_identity] = 0 AND b.[is_computed] = 0 AND TYPE_NAME(b.[system_type_id]) NOT IN (N'timestamp'));
    DECLARE @bakIns NVARCHAR(MAX) = N'INSERT INTO [dbo].[Bak_QALeftovers_20261027_DepartmentApprovalStage] (' + @bakCols + N') SELECT ' + @bakCols
        + N' FROM [dbo].[DepartmentApprovalStage] WHERE [DepartmentId] = 3814;';
    EXEC (@bakIns);
END
COMMIT TRANSACTION;
SELECT N'SIM_SETUP_OK' AS RESULT,
    (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = 21 AND [Section] = 1) AS prep_rows,
    (SELECT COUNT(*) FROM [dbo].[Asset] WHERE [DepartmentId] = 3814) AS assets_on_3814,
    (SELECT COUNT(*) FROM [dbo].[Users] WHERE [DepartmentId] = 3814) AS users_on_3814,
    (SELECT COUNT(*) FROM [dbo].[DepartmentApprovalStage] WHERE [DepartmentId] = 3814) AS stages_on_3814,
    (SELECT COUNT(*) FROM [dbo].[PurchaseRequest] WHERE [TargetDepartmentId] = 3814) AS requisitions_targeting_3814;
"""

# Scratch-only helper (NOT part of any run order): lets the 03t delete path be exercised on a scratch restore after 03t
# has refused on the real local data. It detaches the blockers of Test-WF 1613 on the SCRATCH copy only.
SIM_UNBLOCK_1613 = HDR + """-- SIM_01t_unblock_1613  LOCAL SCRATCH COPY ONLY (AssetManagementModuleDb_Scratch116*). NEVER on live, never on the dev DB.
-- Not a kit step and not approved for any real database. On the scratch copy only, it removes what makes 03t refuse
-- for Test-WF unit 1613 'ZZ-QA3-Grade-1' so the 03t delete path (and 02c / 03c after it) can be exercised:
--   * its child units (ParentDepartmentId = 1613) become top-level (ParentDepartmentId NULL);
--   * Bak_SmokeDept_20261027 rows with ParentDepartmentId = 1613 get NULL.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb[_]Scratch116%'
BEGIN
    RAISERROR(N'SIM_01t NOT RUN: scratch database only.', 16, 1);
    RETURN;
END
DECLARE @children INT = 0, @bak INT = 0;
BEGIN TRANSACTION;
UPDATE [dbo].[Department] SET [ParentDepartmentId] = NULL WHERE [ParentDepartmentId] = 1613 AND [OrganizationId] = 13;
SET @children = @@ROWCOUNT;
IF OBJECT_ID(N'dbo.Bak_SmokeDept_20261027', N'U') IS NOT NULL
BEGIN
    EXEC sp_executesql N'UPDATE [dbo].[Bak_SmokeDept_20261027] SET [ParentDepartmentId] = NULL WHERE [ParentDepartmentId] = 1613; SET @n = @@ROWCOUNT;', N'@n INT OUTPUT', @n = @bak OUTPUT;
END
COMMIT TRANSACTION;
SELECT N'SIM_UNBLOCK_OK' AS RESULT, @children AS child_units_detached, @bak AS bak_rows_set_null;
"""

def write(path, text):
    check_console(os.path.basename(path), text)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w', encoding='utf-8', newline='') as f:
        f.write(text.replace('\r\n', '\n').replace('\n', '\r\n'))

if __name__ == '__main__':
    repo = sys.argv[1]
    kit = os.path.join(repo, 'database', 'scripts', 'ops', 'LiveDB_Update_20261116_116')
    schema = open(os.path.join(os.path.dirname(__file__), 'schema116.sql'), encoding='utf-8').read()
    write(os.path.join(repo, 'database', 'scripts', '004_Migrations', '116_OrganizationSection.sql'), schema)
    guarded = HDR + '-- 03a_schema_116  CHANGE (one transaction).  Same as 004_Migrations/116_OrganizationSection.sql plus the backup guard.\n-- Expected RESULT: 116_SCHEMA_OK.\n' + DBGUARD.replace('{STEP}', '03a') + BACKUPGUARD.replace('{STEP}', '03a') + schema
    write(os.path.join(kit, '01_backup.sql'), BACKUP)
    write(os.path.join(kit, '01b_backup_check.sql'), BACKUPCHECK)
    write(os.path.join(kit, '03a_schema_116.sql'), guarded)
    write(os.path.join(kit, 'rollback', '99_ROLLBACK_116_schema_DO_NOT_RUN.sql'), ROLLBACK)
    v = VARIANTS['LIVE_NIS_org21']
    write(os.path.join(kit, '02_precheck_NIS_org21.sql'), precheck('LIVE_NIS_org21', v))
    write(os.path.join(kit, '03b_sections_NIS_org21.sql'), change('LIVE_NIS_org21', v))
    write(os.path.join(kit, '04_verify_NIS_org21.sql'), verify('LIVE_NIS_org21', v))
    loc = os.path.join(kit, 'local_validation_LOCAL_ONLY')
    for name in ('LOCAL_NIS_org21', 'LOCAL_TESTWF_org13', 'SIM_LIVE_PATH_org21'):
        v = VARIANTS[name]
        write(os.path.join(loc, name + '_02_precheck.sql'), precheck(name, v))
        write(os.path.join(loc, name + '_03b_sections.sql'), change(name, v))
        write(os.path.join(loc, name + '_04_verify.sql'), verify(name, v))
    write(os.path.join(loc, 'SIM_00_setup_SCRATCH_ONLY.sql'), SIM_SETUP)
    write(os.path.join(loc, 'SIM_01t_unblock_1613_SCRATCH_ONLY.sql'), SIM_UNBLOCK_1613)
    import testwf
    write(os.path.join(kit, '02t_precheck_TESTWF_org13_unit_1613.sql'), testwf.precheck())
    write(os.path.join(kit, '03t_delete_TESTWF_org13_unit_1613.sql'), testwf.change())
    write(os.path.join(kit, '04t_verify_TESTWF_org13_unit_1613.sql'), testwf.verify())
    import roomnames
    write(os.path.join(kit, '02c_precheck_unit_names.sql'), roomnames.precheck())
    write(os.path.join(kit, '03c_unit_names.sql'), roomnames.change())
    write(os.path.join(kit, '04c_verify_unit_names.sql'), roomnames.verify())
    write(os.path.join(kit, 'rollback', '99c_ROLLBACK_unit_names_DO_NOT_RUN.sql'), roomnames.rollback())
    print('written', kit)
