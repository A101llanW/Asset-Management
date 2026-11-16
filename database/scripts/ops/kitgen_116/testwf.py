# Kit 116 step 03t (Allan 2026-11-16 12:59 EAT, "DELETE it"): delete the Test-WF (org 13) QA unit 'ZZ-QA3-Grade-1'
# (local Id 1613), so the 02c unit-name precheck has no 'Grade' text it cannot fix. Guarded: by Id AND company AND
# exact name; refuses (nothing deleted) if any reference to the unit remains. Same rule as the 1614 delete: only
# AuditLog history is ignored (old audit rows stay as history). Unlike 1614, Bak_ snapshot rows that point at this
# unit are NOT cleared (not approved for this unit): they also refuse. Runs before 02c / 03c.
from common import HDR, DBGUARD, BACKUPGUARD, REFCOLS, COUNTREFS

UNIT = dict(id=1613, org=13, orgName='Test-WF', name='ZZ-QA3-Grade-1')

def sq(s):
    return "N'" + s.replace("'", "''") + "'"

CONFIG = """DECLARE @org INT = %d;
DECLARE @orgName NVARCHAR(400) = %s;
DECLARE @delId INT = %d;
DECLARE @delName NVARCHAR(400) = %s;
""" % (UNIT['org'], sq(UNIT['orgName']), UNIT['id'], sq(UNIT['name']))

DECLS = """DECLARE @refCols TABLE ([SchemaName] SYSNAME, [TableName] SYSNAME, [ColumnName] SYSNAME, [Snapshot] BIT NOT NULL, [Nullable] BIT NOT NULL);
DECLARE @refCounts TABLE ([ColumnRef] NVARCHAR(300), [Rows] INT);
DECLARE @refSql NVARCHAR(MAX);
DECLARE @state NVARCHAR(40) = NULL, @why NVARCHAR(2000) = NULL, @refList NVARCHAR(2000) = NULL, @otherId INT = NULL;
"""

# Sets @state: ALREADY_APPLIED | NOT_PRESENT | MISMATCH | HAS_REFERENCES | READY (and @why / @refList).
STATE = """IF NOT EXISTS (SELECT 1 FROM [dbo].[Organization] WHERE [Id] = @org AND [Name] = @orgName)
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
""" + REFCOLS.replace('\n', '\n    ').rstrip() + """
""" + ('    ' + COUNTREFS.replace('{ID}', 'delId').replace('\n', '\n    ')).rstrip() + """
    SET @refList = LEFT((SELECT STRING_AGG(CAST([ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) AS NVARCHAR(MAX)), N'; ') WITHIN GROUP (ORDER BY [ColumnRef])
        FROM @refCounts WHERE [Rows] > 0), 2000);
    IF @refList IS NOT NULL
    BEGIN
        SET @state = N'HAS_REFERENCES';
        SET @why = N'unit ' + CAST(@delId AS NVARCHAR(10)) + N' ' + @delName + N' is still referenced (only AuditLog history is ignored; Bak_ rows count for this unit): ' + @refList;
    END
    ELSE SET @state = N'READY';
END
"""

def precheck():
    return HDR + """-- 02t_precheck_TESTWF_org13_unit_1613  READ-ONLY.  Step 03t of migration 116.
-- Unit to delete: Test-WF (OrganizationId 13) 'ZZ-QA3-Grade-1', Id 1613 (local id; Allan 2026-11-16 12:59 EAT "DELETE it").
-- Counts every reference to it (all foreign keys to Department plus the non-FK int ...DepartmentId columns, child units
-- through ParentDepartmentId, assets, Bak_ snapshot tables). Only AuditLog history is ignored (kept as history).
-- Expected RESULT: READY (03t will delete it), or NOT_PRESENT / ALREADY_APPLIED (nothing to do in this database).
-- FAIL = stop: a mismatch (id / company / name differ) or references remain (listed); fix by hand first.
SET NOCOUNT ON;
""" + DBGUARD.replace('{STEP}', '02t_precheck') + CONFIG + DECLS + STATE + """SELECT CASE WHEN @state IN (N'READY', N'NOT_PRESENT', N'ALREADY_APPLIED') THEN @state ELSE N'FAIL' END AS RESULT,
    @state AS state, @why AS problems, @delId AS unit_id, @org AS organization_id,
    (SELECT TOP 1 [Name] + N' (' + ISNULL([Code], N'') + N', kind ' + CAST([DepartmentKind] AS NVARCHAR(5)) + N', active ' + CAST(CAST([IsActive] AS INT) AS NVARCHAR(5)) + N')'
     FROM [dbo].[Department] WHERE [Id] = @delId) AS unit_now,
    (SELECT COUNT(*) FROM [dbo].[Department] WHERE [ParentDepartmentId] = @delId) AS child_units,
    (SELECT COUNT(*) FROM [dbo].[Asset] WHERE [DepartmentId] = @delId) AS assets_on_unit,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [EntityType] = N'Department' AND [EntityId] = CAST(@delId AS NVARCHAR(20))) AS audit_history_rows_kept;
"""

def change():
    return HDR + """-- 03t_delete_TESTWF_org13_unit_1613  CHANGE (one transaction, XACT_ABORT).  Step 03t of migration 116.
-- Deletes Test-WF (OrganizationId 13) unit 'ZZ-QA3-Grade-1', Id 1613, ONLY if the Id, company and exact name match and
-- NO reference to it remains (child units, assets, any FK or ...DepartmentId column, Bak_ snapshot rows). Only AuditLog
-- history is ignored (old audit rows stay). Otherwise it stops with a clear message and deletes nothing.
-- Refuses without a verified COPY_ONLY pre_116 backup from the last 2 hours (01_backup / 01b_backup_check).
-- One AuditLog row (Migration116.TestWFUnitDelete) keeps the full old row as JSON. Rollback: restore the 01 backup
-- (or re-insert the row from that JSON with IDENTITY_INSERT, by hand).
-- Run before 02c / 03c. Expected RESULT: TESTWF_UNIT_DELETE_OK (or NOT_PRESENT / ALREADY_APPLIED: nothing to do).
SET NOCOUNT ON;
SET XACT_ABORT ON;
""" + DBGUARD.replace('{STEP}', '03t') + BACKUPGUARD.replace('{STEP}', '03t') + CONFIG + DECLS + """DECLARE @now DATETIME = GETUTCDATE(), @deleted INT = 0, @oldRow NVARCHAR(MAX);
DECLARE @actor NVARCHAR(256) = LEFT(N'migration116:' + SUSER_SNAME(), 256);
""" + STATE + """IF @state IN (N'NOT_PRESENT', N'ALREADY_APPLIED')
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
"""

def verify():
    return HDR + """-- 04t_verify_TESTWF_org13_unit_1613  READ-ONLY.  Step 03t of migration 116.
-- Expected RESULT: ALL_PASS: unit 1613 'ZZ-QA3-Grade-1' is gone from Test-WF (or was never in this database), no unit of
-- company 13 has that name, and no reference to id 1613 is left (FKs, ...DepartmentId columns, Bak_ tables;
-- AuditLog history is kept on purpose).
SET NOCOUNT ON;
""" + DBGUARD.replace('{STEP}', '04t_verify') + CONFIG + DECLS + """DECLARE @fail TABLE ([Check] NVARCHAR(600));
""" + REFCOLS + COUNTREFS.replace('{ID}', 'delId') + """IF EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Name] = @delName)
    INSERT INTO @fail VALUES (N'unit ' + CAST(@delId AS NVARCHAR(10)) + N' ' + @delName + N' still exists');
IF EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [OrganizationId] = @org AND [Name] = @delName)
    INSERT INTO @fail VALUES (N'company ' + CAST(@org AS NVARCHAR(10)) + N' still has a unit named ' + @delName);
IF NOT EXISTS (SELECT 1 FROM [dbo].[Department] WHERE [Id] = @delId)
    INSERT INTO @fail SELECT N'reference to deleted unit ' + CAST(@delId AS NVARCHAR(10)) + N': ' + [ColumnRef] + N'=' + CAST([Rows] AS NVARCHAR(10)) FROM @refCounts WHERE [Rows] > 0;
SELECT CASE WHEN EXISTS (SELECT 1 FROM @fail) THEN N'FAIL' ELSE N'ALL_PASS' END AS RESULT,
    (SELECT STRING_AGG(CAST([Check] AS NVARCHAR(MAX)), N' | ') FROM @fail) AS failed,
    @delId AS unit_id, @org AS organization_id,
    CASE WHEN EXISTS (SELECT 1 FROM [dbo].[AuditLog] WHERE [Action] = N'Migration116.TestWFUnitDelete' AND [EntityId] = CAST(@delId AS NVARCHAR(20)))
         THEN N'deleted by 03t' ELSE N'not deleted by 03t (not present here)' END AS how,
    (SELECT COUNT(*) FROM [dbo].[AuditLog] WHERE [EntityType] = N'Department' AND [EntityId] = CAST(@delId AS NVARCHAR(20))) AS audit_history_rows_kept;
"""
