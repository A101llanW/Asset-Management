-- 04_verify READ-ONLY. Expected RESULT = ALL_PASS.
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN the change script until Allan explicitly approves this exact change.
-- Script prep only until that approval. STAGED ONLY. Nothing on live, nothing on the real local DB, until then.
-- Purpose: every one of the 77 NIS org 21 rooms holds Allan's exact chosen bare code.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'04_verify NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END
IF COL_LENGTH(N'dbo.Department', N'AssetTagPrefix') IS NULL
BEGIN
    RAISERROR(N'04_verify FAIL: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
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

SELECT c.[DepartmentId], c.[CsvName], d.[Name] AS [StoredName], c.[ChosenCode],
       NULLIF(LTRIM(RTRIM(d.[AssetTagPrefix])), N'') AS [CurrentPrefix],
       d.[IsActive], d.[DepartmentKind],
       CASE
           WHEN d.[Id] IS NULL THEN N'FAIL: room_id does not exist in org 21'
           WHEN d.[IsActive] = 0 THEN N'FAIL: inactive'
           WHEN d.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N'' THEN N'FAIL: prefix still empty'
           WHEN UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) <> c.[ChosenCode] THEN N'FAIL: prefix is [' + LTRIM(RTRIM(d.[AssetTagPrefix])) + N'] not [' + c.[ChosenCode] + N']'
           ELSE N'OK'
       END AS [note]
FROM @chosen c
LEFT JOIN [dbo].[Department] d ON d.[Id] = c.[DepartmentId] AND d.[OrganizationId] = @org
ORDER BY c.[DepartmentId];

DECLARE @fail INT = (
    SELECT COUNT(*)
    FROM @chosen c
    LEFT JOIN [dbo].[Department] d ON d.[Id] = c.[DepartmentId] AND d.[OrganizationId] = @org
    WHERE d.[Id] IS NULL
       OR d.[IsActive] = 0
       OR d.[AssetTagPrefix] IS NULL
       OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N''
       OR UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) <> c.[ChosenCode]
);
DECLARE @dupes INT = (
    SELECT COUNT(*) FROM (
        SELECT UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) AS [Prefix]
        FROM [dbo].[Department] d
        WHERE d.[OrganizationId] = @org
          AND d.[IsActive] = 1
          AND d.[AssetTagPrefix] IS NOT NULL
          AND LTRIM(RTRIM(d.[AssetTagPrefix])) <> N''
        GROUP BY UPPER(LTRIM(RTRIM(d.[AssetTagPrefix])))
        HAVING COUNT(*) > 1
    ) x
);
DECLARE @ok INT = ((SELECT COUNT(*) FROM @chosen) - @fail);
DECLARE @result NVARCHAR(40) = CASE WHEN @fail = 0 AND @dupes = 0 THEN N'ALL_PASS' ELSE N'SOME_FAIL' END;
SELECT @result AS RESULT, @ok AS ok_rows, @fail AS fail_rows, @dupes AS duplicate_active_prefixes, (SELECT COUNT(*) FROM @chosen) AS chosen_rows, DB_NAME() AS [database], GETDATE() AS finished_server_time;
