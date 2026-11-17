-- 02_precheck READ-ONLY. Expected RESULT = READY (or ALREADY_APPLIED: skip 03 and run 04_verify).
-- Otherwise RESULT NOT_READY with a per-row reason list; do not run 03_change.
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN the change script until Allan explicitly approves this exact change.
-- Script prep only until that approval. STAGED ONLY. Nothing on live, nothing on the real local DB, until then.
-- Purpose: precheck Allan's 77 NIS org 21 bare room codes (allan_choices_NIS.csv).
-- READY only if: (a) every room_id exists in org 21 as an active department;
-- (b) stored name matches the CSV name, case- and whitespace-insensitive, accepting stored
--     "Grade NN" as matching CSV "Year NN" / "YNN" (116 Grade-to-Year rename), reported per row;
-- (c) chosen codes are unique within the CSV;
-- (d) no chosen code clashes with any OTHER active unit's AssetTagPrefix in org 21;
-- (e) a room that already holds the exact code is ALREADY_APPLIED; a room that holds a
--     different non-empty code is a blocker (will not overwrite).
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'02_precheck NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END
IF COL_LENGTH(N'dbo.Department', N'AssetTagPrefix') IS NULL
BEGIN
    RAISERROR(N'02_precheck FAIL: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
    RETURN;
END

DECLARE @org INT = 21;
DECLARE @chosen TABLE (
    [DepartmentId] INT NOT NULL PRIMARY KEY,
    [CsvName] NVARCHAR(200) NOT NULL,
    [ChosenCode] NVARCHAR(20) NOT NULL
);
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1493, N'Administration', N'ADMIN');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1518, N'Beryl''s Class', N'BER');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1517, N'Examinations', N'EXAM');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1516, N'Library', N'LIB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1508, N'Art room', N'ART');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1509, N'Music Room', N'MUSIC');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1534, N'Year 10A', N'Y10A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1535, N'Year 10B', N'Y10B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1537, N'Year 11A', N'Y11A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1538, N'Year 11B', N'Y11B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1539, N'Year 11C', N'Y11C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1540, N'Year 11D', N'Y11D');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1542, N'Year 12A', N'Y12A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1543, N'Year 12B', N'Y12B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1544, N'Year 12C', N'Y12C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1546, N'Year 13A', N'Y13A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1547, N'Year 13B', N'Y13B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1548, N'Year 13C', N'Y13C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1549, N'Year 13D', N'Y13D');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1551, N'Year 2A', N'Y2A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1552, N'Year 2B', N'Y2B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1553, N'Year 2C', N'Y2C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1555, N'Year 3A', N'Y3A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1556, N'Year 3B', N'Y3B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1557, N'Year 3C', N'Y3C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1559, N'Year 4A', N'Y4A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1560, N'Year 4B', N'Y4B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1561, N'Year 4C', N'Y4C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1563, N'Year 5A', N'Y5A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1564, N'Year 5B', N'Y5B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1565, N'Year 5C', N'Y5C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1567, N'Year 6A', N'Y6A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1568, N'Year 6B', N'Y6B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1570, N'Year 7A', N'Y7A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1571, N'Year 7B', N'Y7B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1572, N'Year 7C', N'Y7C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1573, N'Year 7D', N'Y7D');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1575, N'Year 8A', N'Y8A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1576, N'Year 8B', N'Y8B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1577, N'Year 8C', N'Y8C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1579, N'Year 9A', N'Y9A');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1580, N'Year 9B', N'Y9B');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1581, N'Year 9C', N'Y9C');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2703, N'Farm A', N'FARMA');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2704, N'Farm B', N'FARMB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2698, N'Galaxy A', N'GALAXYA');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2699, N'Galaxy B', N'GALAXYB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2700, N'Galaxy C', N'GALAXYC');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2701, N'Jungle A', N'JUNGLEA');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2702, N'Jungle B', N'JUNGLEB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (2705, N'Rainbow', N'RAINBOW');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1510, N'Biology Lab', N'BIOLAB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1511, N'Biology Prep room', N'BIOPREP');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1512, N'Chemistry Lab', N'CHEMLAB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1513, N'Chemistry prep room', N'CHEMPREP');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1515, N'Food Lab', N'FOODLAB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1514, N'Physics Lab', N'PHYLAB');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1519, N'Meet Room', N'MEET');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1520, N'Reception Area', N'RECEP');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1521, N'S/H Teacher''s office', N'SH');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1507, N'Boarding', N'BOARDING');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1504, N'Counselling', N'COUNSEL');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1502, N'Dining', N'DINING');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1494, N'Information Technology', N'IT');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1505, N'Learning Support', N'LS');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1503, N'Sports', N'SPORT');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1532, N'wellness', N'WELL');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1531, N'counsellor''s office', N'COUOFF');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1523, N'AV Room', N'AV');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1522, N'ICT', N'ICT');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1526, N'James IT Office', N'ITOFFICE');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1524, N'Media room', N'MEDIA');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1525, N'Studio Room', N'STUDIO');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1527, N'Field', N'FIELD');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1528, N'Green Area', N'GREENAREA');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1529, N'Green Field', N'GFIELD');
INSERT INTO @chosen ([DepartmentId], [CsvName], [ChosenCode]) VALUES (1530, N'Sport''s office', N'SPORTS');

IF OBJECT_ID(N'tempdb..#rows') IS NOT NULL DROP TABLE #rows;
CREATE TABLE #rows (
    [DepartmentId] INT NOT NULL PRIMARY KEY,
    [CsvName] NVARCHAR(200) NOT NULL,
    [StoredName] NVARCHAR(200) NULL,
    [ChosenCode] NVARCHAR(20) NOT NULL,
    [CurrentPrefix] NVARCHAR(20) NULL,
    [IsActive] BIT NULL,
    [DepartmentKind] INT NULL,
    [OrganizationId] INT NULL,
    [NameMatchKind] NVARCHAR(20) NOT NULL,
    [Status] NVARCHAR(40) NOT NULL,
    [Reason] NVARCHAR(400) NOT NULL,
    [IsBlocker] BIT NOT NULL,
    [WouldSet] BIT NOT NULL,
    [AlreadyApplied] BIT NOT NULL,
    [GradeYearAccepted] BIT NOT NULL
);

INSERT INTO #rows (
    [DepartmentId], [CsvName], [StoredName], [ChosenCode], [CurrentPrefix],
    [IsActive], [DepartmentKind], [OrganizationId], [NameMatchKind], [Status], [Reason],
    [IsBlocker], [WouldSet], [AlreadyApplied], [GradeYearAccepted]
)
SELECT
    c.[DepartmentId],
    c.[CsvName],
    d.[Name],
    c.[ChosenCode],
    NULLIF(LTRIM(RTRIM(d.[AssetTagPrefix])), N''),
    d.[IsActive],
    d.[DepartmentKind],
    d.[OrganizationId],
    CASE
        WHEN d.[Id] IS NULL THEN N'missing'
        WHEN csvn.norm = storedn.norm AND _csvnu.u = _storednu.u THEN N'exact'
        WHEN csvn.norm = storedn.norm THEN N'grade_year'
        ELSE N'mismatch'
    END,
    N'pending',
    N'pending',
    0, 0, 0, 0
FROM @chosen c
LEFT JOIN [dbo].[Department] d ON d.[Id] = c.[DepartmentId] AND d.[OrganizationId] = @org
CROSS APPLY (
    SELECT REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(c.[CsvName], N''))), CHAR(9), N' '), CHAR(13), N' '), CHAR(10), N' ') AS s1
) _csvns
CROSS APPLY (
    SELECT LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(_csvns.s1, N'  ', N' '), N'  ', N' '), N'  ', N' '))) AS s2
) _csvnc
CROSS APPLY (
    SELECT UPPER(_csvnc.s2) AS u
) _csvnu
CROSS APPLY (
    SELECT CASE
        WHEN _csvnu.u LIKE N'GRADE %' THEN N'YEAR ' + LTRIM(SUBSTRING(_csvnu.u, 7, 50))
        WHEN _csvnu.u LIKE N'YEAR %' THEN N'YEAR ' + LTRIM(SUBSTRING(_csvnu.u, 6, 50))
        WHEN _csvnu.u LIKE N'Y[0-9]%' THEN N'YEAR ' + SUBSTRING(_csvnu.u, 2, 50)
        ELSE _csvnu.u
    END AS norm
) csvn
CROSS APPLY (
    SELECT REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(d.[Name], N''))), CHAR(9), N' '), CHAR(13), N' '), CHAR(10), N' ') AS s1
) _storedns
CROSS APPLY (
    SELECT LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(_storedns.s1, N'  ', N' '), N'  ', N' '), N'  ', N' '))) AS s2
) _storednc
CROSS APPLY (
    SELECT UPPER(_storednc.s2) AS u
) _storednu
CROSS APPLY (
    SELECT CASE
        WHEN _storednu.u LIKE N'GRADE %' THEN N'YEAR ' + LTRIM(SUBSTRING(_storednu.u, 7, 50))
        WHEN _storednu.u LIKE N'YEAR %' THEN N'YEAR ' + LTRIM(SUBSTRING(_storednu.u, 6, 50))
        WHEN _storednu.u LIKE N'Y[0-9]%' THEN N'YEAR ' + SUBSTRING(_storednu.u, 2, 50)
        ELSE _storednu.u
    END AS norm
) storedn
;

UPDATE r
    SET [Status] = N'NOT_READY',
        [Reason] = N'chosen code is not unique in the CSV',
        [IsBlocker] = 1
FROM #rows r
WHERE EXISTS (
    SELECT 1 FROM @chosen x
    WHERE x.[ChosenCode] = r.[ChosenCode]
    GROUP BY x.[ChosenCode]
    HAVING COUNT(*) > 1
);

UPDATE #rows
    SET [Status] = N'NOT_READY',
        [Reason] = N'room_id does not exist in org 21',
        [IsBlocker] = 1
WHERE [IsBlocker] = 0 AND [OrganizationId] IS NULL;

UPDATE #rows
    SET [Status] = N'NOT_READY',
        [Reason] = N'room exists in org 21 but is inactive',
        [IsBlocker] = 1
WHERE [IsBlocker] = 0 AND [IsActive] = 0;

UPDATE #rows
    SET [Status] = N'NOT_READY',
        [Reason] = N'stored name does not match CSV name (not a Grade-to-Year equivalent): stored=[' + ISNULL([StoredName], N'') + N'] csv=[' + [CsvName] + N']',
        [IsBlocker] = 1
WHERE [IsBlocker] = 0 AND [NameMatchKind] = N'mismatch';

UPDATE #rows
    SET [GradeYearAccepted] = 1
WHERE [NameMatchKind] = N'grade_year';

UPDATE #rows
    SET [Status] = N'NOT_READY',
        [Reason] = N'room already holds a different code [' + [CurrentPrefix] + N']; will not overwrite (blocker)',
        [IsBlocker] = 1
WHERE [IsBlocker] = 0
  AND [CurrentPrefix] IS NOT NULL
  AND UPPER([CurrentPrefix]) <> [ChosenCode];

UPDATE #rows
    SET [Status] = N'ALREADY_APPLIED',
        [Reason] = N'room already holds the exact chosen code',
        [AlreadyApplied] = 1
WHERE [IsBlocker] = 0
  AND [CurrentPrefix] IS NOT NULL
  AND UPPER([CurrentPrefix]) = [ChosenCode];

UPDATE r
    SET [Status] = N'NOT_READY',
        [Reason] = N'chosen code clashes with another active org 21 unit id ' + CAST(o.[Id] AS NVARCHAR(20)) + N' (prefix already [' + LTRIM(RTRIM(o.[AssetTagPrefix])) + N'])',
        [IsBlocker] = 1
FROM #rows r
INNER JOIN [dbo].[Department] o
    ON o.[OrganizationId] = @org
   AND o.[IsActive] = 1
   AND o.[Id] <> r.[DepartmentId]
   AND o.[AssetTagPrefix] IS NOT NULL
   AND UPPER(LTRIM(RTRIM(o.[AssetTagPrefix]))) = r.[ChosenCode]
WHERE r.[IsBlocker] = 0
  AND r.[AlreadyApplied] = 0;

UPDATE #rows
    SET [Status] = N'TO_APPLY',
        [Reason] = N'will set bare code',
        [WouldSet] = 1
WHERE [IsBlocker] = 0 AND [AlreadyApplied] = 0 AND [Status] = N'pending';

DECLARE @csv_dups INT = (
    SELECT COUNT(*) FROM (
        SELECT [ChosenCode] FROM @chosen GROUP BY [ChosenCode] HAVING COUNT(*) > 1
    ) x
);
DECLARE @blockers INT = (SELECT COUNT(*) FROM #rows WHERE [IsBlocker] = 1);
DECLARE @already INT = (SELECT COUNT(*) FROM #rows WHERE [AlreadyApplied] = 1);
DECLARE @would INT = (SELECT COUNT(*) FROM #rows WHERE [WouldSet] = 1);
DECLARE @gradeYear INT = (SELECT COUNT(*) FROM #rows WHERE [GradeYearAccepted] = 1);
DECLARE @chosenCount INT = (SELECT COUNT(*) FROM @chosen);

SELECT DB_NAME() AS [database], GETDATE() AS server_time, @org AS organization_id, @chosenCount AS chosen_rows;
SELECT [DepartmentId], [CsvName], [StoredName], [ChosenCode], [CurrentPrefix],
       [IsActive], [DepartmentKind], [NameMatchKind], [Status], [Reason],
       [IsBlocker], [WouldSet], [AlreadyApplied], [GradeYearAccepted]
FROM #rows
ORDER BY [IsBlocker] DESC, [DepartmentId];

DECLARE @result NVARCHAR(40) =
    CASE
        WHEN @blockers > 0 THEN N'NOT_READY'
        WHEN @would = 0 THEN N'ALREADY_APPLIED'
        ELSE N'READY'
    END;
SELECT @result AS RESULT,
       @would AS would_set,
       @already AS already_applied,
       @blockers AS blockers,
       @gradeYear AS grade_year_accepted,
       @csv_dups AS csv_duplicate_codes,
       @chosenCount AS chosen_rows,
       DB_NAME() AS [database],
       GETDATE() AS finished_server_time;
