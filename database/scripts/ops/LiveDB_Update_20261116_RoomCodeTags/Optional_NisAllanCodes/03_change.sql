-- 03_change  one transaction. Expected RESULT = NisAllanCodes_OK (also on a re-run).
-- Refuses to run unless a COPY_ONLY full backup of this database finished in the last 2 hours
-- with file name AssetManagementModuleDb_pre_NisAllanCodes_*.bak (see 01_backup + 01b_backup_check).
-- Also refuses if the precheck would return NOT_READY (will not overwrite a different non-empty code).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN the change script until Allan explicitly approves this exact change.
-- Script prep only until that approval. STAGED ONLY. Nothing on live, nothing on the real local DB, until then.
-- Purpose: set NIS org 21 Department.AssetTagPrefix to Allan's 77 bare room codes. Idempotent.
-- Existing asset tags are never rewritten.

DECLARE @guardMsg NVARCHAR(2000) = NULL;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
    SET @guardMsg = N'NOT RUN: connect to the AssetManagementModuleDb database first (current database: ' + DB_NAME() + N').';
ELSE
BEGIN
    BEGIN TRY
        IF NOT EXISTS (
            SELECT 1
            FROM msdb.dbo.backupset b
            JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = b.[media_set_id]
            WHERE b.[database_name] = DB_NAME() AND b.[type] = 'D' AND b.[is_copy_only] = 1
              AND b.[has_backup_checksums] = 1 AND b.[is_damaged] = 0
              AND b.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
              AND b.[backup_start_date] >= (SELECT d.[create_date] FROM sys.databases d WHERE d.[name] = DB_NAME())
              AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + N'AssetManagementModuleDb[_]pre[_]NisAllanCodes[_]%.bak'
        )
            SET @guardMsg = N'NOT RUN: no COPY_ONLY full backup of ' + DB_NAME() + N' finished in the last 2 hours with file name AssetManagementModuleDb_pre_NisAllanCodes_*.bak (msdb). Run 01_backup + 01b_backup_check first.';
    END TRY
    BEGIN CATCH
        SET @guardMsg = N'NOT RUN: cannot read msdb.dbo.backupset to confirm the 01 backup: ' + ERROR_MESSAGE();
    END CATCH
END
IF @guardMsg IS NOT NULL
BEGIN
    RAISERROR(N'%s', 16, 1, @guardMsg);
    RETURN;
END

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF COL_LENGTH(N'dbo.Department', N'AssetTagPrefix') IS NULL
BEGIN
    RAISERROR(N'NisAllanCodes NOT RUN: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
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

IF OBJECT_ID(N'tempdb..#eval') IS NOT NULL DROP TABLE #eval;
CREATE TABLE #eval (
    [DepartmentId] INT NOT NULL PRIMARY KEY,
    [ChosenCode] NVARCHAR(20) NOT NULL,
    [IsBlocker] BIT NOT NULL,
    [WouldSet] BIT NOT NULL,
    [AlreadyApplied] BIT NOT NULL,
    [Reason] NVARCHAR(400) NOT NULL
);

INSERT INTO #eval ([DepartmentId], [ChosenCode], [IsBlocker], [WouldSet], [AlreadyApplied], [Reason])
SELECT
    c.[DepartmentId],
    c.[ChosenCode],
    CASE
        WHEN EXISTS (SELECT 1 FROM @chosen x WHERE x.[ChosenCode] = c.[ChosenCode] GROUP BY x.[ChosenCode] HAVING COUNT(*) > 1) THEN 1
        WHEN d.[Id] IS NULL THEN 1
        WHEN d.[IsActive] = 0 THEN 1
        WHEN csvn.norm <> storedn.norm THEN 1
        WHEN NULLIF(LTRIM(RTRIM(d.[AssetTagPrefix])), N'') IS NOT NULL
             AND UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) <> c.[ChosenCode] THEN 1
        WHEN EXISTS (
            SELECT 1 FROM [dbo].[Department] o
            WHERE o.[OrganizationId] = @org AND o.[IsActive] = 1 AND o.[Id] <> c.[DepartmentId]
              AND o.[AssetTagPrefix] IS NOT NULL
              AND UPPER(LTRIM(RTRIM(o.[AssetTagPrefix]))) = c.[ChosenCode]
              AND (d.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N'' OR UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) <> c.[ChosenCode]
        ) THEN 1
        ELSE 0
    END,
    0,
    0,
    CASE
        WHEN EXISTS (SELECT 1 FROM @chosen x WHERE x.[ChosenCode] = c.[ChosenCode] GROUP BY x.[ChosenCode] HAVING COUNT(*) > 1) THEN N'chosen code is not unique in the CSV'
        WHEN d.[Id] IS NULL THEN N'room_id does not exist in org 21'
        WHEN d.[IsActive] = 0 THEN N'room exists in org 21 but is inactive'
        WHEN csvn.norm <> storedn.norm THEN N'stored name does not match CSV name'
        WHEN NULLIF(LTRIM(RTRIM(d.[AssetTagPrefix])), N'') IS NOT NULL
             AND UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) <> c.[ChosenCode] THEN N'room already holds a different code; will not overwrite'
        ELSE N'ok'
    END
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

UPDATE e
    SET [AlreadyApplied] = 1
FROM #eval e
INNER JOIN [dbo].[Department] d ON d.[Id] = e.[DepartmentId] AND d.[OrganizationId] = @org
WHERE e.[IsBlocker] = 0
  AND d.[AssetTagPrefix] IS NOT NULL
  AND UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) = e.[ChosenCode];

UPDATE #eval
    SET [WouldSet] = 1
WHERE [IsBlocker] = 0 AND [AlreadyApplied] = 0;

DECLARE @blockers INT = (SELECT COUNT(*) FROM #eval WHERE [IsBlocker] = 1);
IF @blockers > 0
BEGIN
    DECLARE @sample NVARCHAR(400) = (SELECT TOP 1 N'id ' + CAST([DepartmentId] AS NVARCHAR(20)) + N': ' + [Reason] FROM #eval WHERE [IsBlocker] = 1 ORDER BY [DepartmentId]);
    RAISERROR(N'NisAllanCodes NOT RUN: precheck is NOT_READY (%d blocker(s), first: %s). Run 02_precheck. No rows were changed.', 16, 1, @blockers, @sample);
    RETURN;
END

DECLARE @filled INT = 0;
BEGIN TRANSACTION;
UPDATE d
    SET d.[AssetTagPrefix] = e.[ChosenCode]
FROM [dbo].[Department] d
INNER JOIN #eval e ON e.[DepartmentId] = d.[Id]
WHERE d.[OrganizationId] = @org
  AND e.[WouldSet] = 1
  AND (d.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N'');
SET @filled = @@ROWCOUNT;
COMMIT TRANSACTION;
SELECT N'NisAllanCodes_OK' AS RESULT, @filled AS filled_rooms, (SELECT COUNT(*) FROM #eval WHERE [AlreadyApplied] = 1) AS already_applied, (SELECT COUNT(*) FROM @chosen) AS chosen_rows, DB_NAME() AS [database], GETDATE() AS finished_server_time;
