-- 02_precheck READ-ONLY. Expected RESULT = READY (or ALREADY_APPLIED: skip 03 and run 04_verify).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN until Allan explicitly approves this exact change.
-- Optional: apply proposed_room_codes_20261113.csv codes to active rooms that still have no AssetTagPrefix, when unique.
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

DECLARE @proposed TABLE (
    [OrganizationId] INT NOT NULL,
    [DepartmentId] INT NOT NULL,
    [ProposedCode] NVARCHAR(20) NOT NULL,
    [RoomName] NVARCHAR(200) NULL,
    PRIMARY KEY ([OrganizationId], [DepartmentId])
);
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1493, N'RM-ADMINI', N'Administration');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1518, N'ACA-BERYS', N'Beryl''s Class');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1517, N'ACA-EXAMIN', N'Examinations');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1516, N'ACA-LIBRAR', N'Library');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1508, N'ENT-ART', N'Art room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1509, N'ENT-MUSIC', N'Music Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1534, N'ACA-Y10A', N'Grade 10A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1535, N'ACA-Y10B', N'Grade 10B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1537, N'ACA-Y11A', N'Grade 11A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1538, N'ACA-Y11B', N'Grade 11B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1539, N'ACA-Y11C', N'Grade 11C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1540, N'ACA-Y11D', N'Grade 11D');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1542, N'ACA-Y12A', N'Grade 12A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1543, N'ACA-Y12B', N'Grade 12B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1544, N'ACA-Y12C', N'Grade 12C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1546, N'ACA-Y13A', N'Grade 13A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1547, N'ACA-Y13B', N'Grade 13B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1548, N'ACA-Y13C', N'Grade 13C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1549, N'ACA-Y13D', N'Grade 13D');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1551, N'ACA-Y2A', N'Grade 2A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1552, N'ACA-Y2B', N'Grade 2B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1553, N'ACA-Y2C', N'Grade 2C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1555, N'ACA-Y3A', N'Grade 3A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1556, N'ACA-Y3B', N'Grade 3B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1557, N'ACA-Y3C', N'Grade 3C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1559, N'ACA-Y4A', N'Grade 4A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1560, N'ACA-Y4B', N'Grade 4B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1561, N'ACA-Y4C', N'Grade 4C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1563, N'ACA-Y5A', N'Grade 5A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1564, N'ACA-Y5B', N'Grade 5B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1565, N'ACA-Y5C', N'Grade 5C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1567, N'ACA-Y6A', N'Grade 6A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1568, N'ACA-Y6B', N'Grade 6B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1570, N'ACA-Y7A', N'Grade 7A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1571, N'ACA-Y7B', N'Grade 7B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1572, N'ACA-Y7C', N'Grade 7C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1573, N'ACA-Y7D', N'Grade 7D');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1575, N'ACA-Y8A', N'Grade 8A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1576, N'ACA-Y8B', N'Grade 8B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1577, N'ACA-Y8C', N'Grade 8C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1579, N'ACA-Y9A', N'Grade 9A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1580, N'ACA-Y9B', N'Grade 9B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1581, N'ACA-Y9C', N'Grade 9C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2703, N'KH-FARMA', N'Farm A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2704, N'KH-FARMB', N'Farm B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2698, N'KH-GALAA', N'Galaxy A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2699, N'KH-GALAB', N'Galaxy B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2700, N'KH-GALAC', N'Galaxy C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2701, N'KH-JUNGA', N'Jungle A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2702, N'KH-JUNGB', N'Jungle B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 2705, N'KH-RAINBO', N'Rainbow');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1510, N'SCI-BIOLLAB', N'Biology Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1511, N'SCI-BIOLPRE', N'Biology Prep room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1512, N'SCI-CHEMLAB', N'Chemistry Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1513, N'SCI-CHEMPRE', N'Chemistry prep room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1515, N'SCI-FOODLAB', N'Food Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1514, N'SCI-PHYSLAB', N'Physics Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1519, N'ADMN-MEET', N'Meet Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1520, N'ADMN-RECEARE', N'Reception Area');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1521, N'ADMN-SHTEAC', N'S/H Teacher''s office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1507, N'SUPP-BOARDI', N'Boarding');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1504, N'SUPP-COUNSE', N'Counselling');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1502, N'SUPP-DINING', N'Dining');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1494, N'SUPP-INFOTEC', N'Information Technology');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1505, N'SUPP-LEARSUP', N'Learning Support');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1503, N'SUPP-SPORTS', N'Sports');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1532, N'SUPP-WELLNE', N'wellness');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1531, N'COUN-COUNSOF', N'counsellor''s office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1523, N'IT-AV', N'AV Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1522, N'IT-ICT', N'ICT');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1526, N'IT-JAMEITO', N'James IT Office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1524, N'IT-MEDIA', N'Media room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1525, N'IT-STUDIO', N'Studio Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1527, N'SPT-FIELD', N'Field');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1528, N'SPT-GREEARE', N'Green Area');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1529, N'SPT-GREEFIE', N'Green Field');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (21, 1530, N'SPT-SPORSOF', N'Sport''s office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1456, N'RM-ACADEM', N'Academics');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 250, N'RM-ADMINI', N'Administration');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 253, N'RM-BERYS', N'Beryl''s Class');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 246, N'RM-INFOTEC', N'Information Technology');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 274, N'RM-WELLNE', N'wellness');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 260, N'ACA-EXAMIN', N'Examinations');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 265, N'ACA-LIBRAR', N'Library');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 251, N'ENT-ART', N'Art room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 268, N'ENT-MUSIC', N'Music Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 285, N'ACA-Y10A', N'Grade 10A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 286, N'ACA-Y10B', N'Grade 10B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 287, N'ACA-Y11A', N'Grade 11A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 288, N'ACA-Y11B', N'Grade 11B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 289, N'ACA-Y11C', N'Grade 11C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 290, N'ACA-Y11D', N'Grade 11D');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 291, N'ACA-Y12A', N'Grade 12A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 292, N'ACA-Y12B', N'Grade 12B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 293, N'ACA-Y12C', N'Grade 12C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 294, N'ACA-Y13A', N'Grade 13A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 295, N'ACA-Y13B', N'Grade 13B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 296, N'ACA-Y13C', N'Grade 13C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 297, N'ACA-Y13D', N'Grade 13D');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1466, N'ACA-G2A', N'Grade 2A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1467, N'ACA-Y2B', N'Grade 2B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1468, N'ACA-Y2C', N'Grade 2C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1470, N'ACA-Y3A', N'Grade 3A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1471, N'ACA-Y3B', N'Grade 3B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1472, N'ACA-Y3C', N'Grade 3C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1474, N'ACA-Y4A', N'Grade 4A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1475, N'ACA-Y4B', N'Grade 4B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1476, N'ACA-Y4C', N'Grade 4C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1478, N'ACA-Y5A', N'Grade 5A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1479, N'ACA-Y5B', N'Grade 5B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1480, N'ACA-Y5C', N'Grade 5C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1482, N'ACA-Y6A', N'Grade 6A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1483, N'ACA-Y6B', N'Grade 6B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 275, N'ACA-Y7A', N'Grade 7A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 276, N'ACA-Y7B', N'Grade 7B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 277, N'ACA-Y7C', N'Grade 7C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 278, N'ACA-Y7D', N'Grade 7D');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 279, N'ACA-Y8A', N'Grade 8A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 280, N'ACA-Y8B', N'Grade 8B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 281, N'ACA-Y8C', N'Grade 8C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 282, N'ACA-Y9A', N'Grade 9A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 283, N'ACA-Y9B', N'Grade 9B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 284, N'ACA-Y9C', N'Grade 9C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2713, N'KH-FARMA', N'Farm A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2714, N'KH-FARMB', N'Farm B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2708, N'KH-GALAA', N'Galaxy A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2709, N'KH-GALAB', N'Galaxy B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2710, N'KH-GALAC', N'Galaxy C');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2711, N'KH-JUNGA', N'Jungle A');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2712, N'KH-JUNGB', N'Jungle B');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2715, N'KH-RAINBO', N'Rainbow');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 254, N'SCI-BIOLLAB', N'Biology Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 255, N'SCI-BIOLPRE', N'Biology Prep room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 256, N'SCI-CHEMLAB', N'Chemistry Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 257, N'SCI-CHEMPRE', N'Chemistry prep room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 261, N'SCI-FOODLAB', N'Food Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 269, N'SCI-PHYSLAB', N'Physics Lab');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 247, N'ADMN-FINANC', N'Finance');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 267, N'ADMN-MEET', N'Meet Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 270, N'ADMN-RECEARE', N'Reception Area');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 271, N'ADMN-SHTEAC', N'S/H Teacher''s office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 252, N'IT-AV', N'AV Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 298, N'IT-ICT', N'ICT');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 264, N'IT-JAMEITO', N'James IT Office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 266, N'IT-MEDIA', N'Media room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 273, N'IT-STUDIO', N'Studio Room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1445, N'QS1-QA1001', N'QA Room 1001');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1450, N'QPR-QAPR14', N'QA-PR14-Reprove Room 561499');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 259, N'SUPP-DINING', N'Dining');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 258, N'COUN-COUNSOF', N'counsellor''s office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 1464, N'SPT-FIELD', N'Field');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 262, N'SPT-GREEARE', N'Green Area');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 263, N'SPT-GREEFIE', N'Green Field');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 272, N'SPT-SPORSOF', N'Sport''s office');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2678, N'TEST-CONFER', N'Conference room');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2680, N'TEST-TEST2', N'test 2');
INSERT INTO @proposed ([OrganizationId], [DepartmentId], [ProposedCode], [RoomName]) VALUES (13, 2683, N'ET-FASHDES', N'Fashion & Design Room');

IF OBJECT_ID(N'tempdb..#fill') IS NOT NULL DROP TABLE #fill;
CREATE TABLE #fill (
    [OrganizationId] INT NOT NULL,
    [DepartmentId] INT NOT NULL,
    [RoomName] NVARCHAR(200) NULL,
    [Prefix] NVARCHAR(20) NOT NULL,
    PRIMARY KEY ([OrganizationId], [DepartmentId])
);

INSERT INTO #fill ([OrganizationId], [DepartmentId], [RoomName], [Prefix])
SELECT p.[OrganizationId], p.[DepartmentId], d.[Name], p.[ProposedCode]
FROM @proposed p
INNER JOIN [dbo].[Department] d ON d.[Id] = p.[DepartmentId] AND d.[OrganizationId] = p.[OrganizationId]
WHERE d.[IsActive] = 1
  AND (d.[DepartmentKind] = 2 OR d.[DepartmentKind] = 4)
  AND (d.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N'')
  AND NOT EXISTS (
        SELECT 1
        FROM [dbo].[Department] other
        WHERE other.[IsActive] = 1
          AND other.[Id] <> p.[DepartmentId]
          AND other.[OrganizationId] = p.[OrganizationId]
          AND other.[AssetTagPrefix] IS NOT NULL
          AND UPPER(LTRIM(RTRIM(other.[AssetTagPrefix]))) = p.[ProposedCode]
  )
  AND NOT EXISTS (
        SELECT 1
        FROM @proposed earlier
        INNER JOIN [dbo].[Department] ed ON ed.[Id] = earlier.[DepartmentId] AND ed.[OrganizationId] = earlier.[OrganizationId]
        WHERE earlier.[OrganizationId] = p.[OrganizationId]
          AND earlier.[ProposedCode] = p.[ProposedCode]
          AND earlier.[DepartmentId] <> p.[DepartmentId]
          AND p.[DepartmentId] > earlier.[DepartmentId]
          AND ed.[IsActive] = 1
          AND (ed.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(ed.[AssetTagPrefix])) = N'')
  );

SELECT DB_NAME() AS [database], GETDATE() AS server_time;
SELECT COUNT(*) AS proposed_rows FROM @proposed;
SELECT COUNT(*) AS would_fill FROM #fill;
SELECT p.[OrganizationId], p.[DepartmentId], p.[RoomName], p.[ProposedCode],
       CASE
           WHEN d.[Id] IS NULL THEN N'skip: room not found in this database'
           WHEN d.[IsActive] = 0 THEN N'skip: inactive'
           WHEN d.[DepartmentKind] <> 2 AND d.[DepartmentKind] <> 4 THEN N'skip: not a room or class'
           WHEN d.[AssetTagPrefix] IS NOT NULL AND LTRIM(RTRIM(d.[AssetTagPrefix])) <> N'' AND UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) = p.[ProposedCode] THEN N'already applied'
           WHEN d.[AssetTagPrefix] IS NOT NULL AND LTRIM(RTRIM(d.[AssetTagPrefix])) <> N'' THEN N'skip: already has a different code'
           WHEN NOT EXISTS (SELECT 1 FROM #fill f WHERE f.[DepartmentId] = p.[DepartmentId] AND f.[OrganizationId] = p.[OrganizationId]) THEN N'skip: not unique or not eligible'
           ELSE N'will set'
       END AS [note],
       d.[AssetTagPrefix] AS current_prefix
FROM @proposed p
LEFT JOIN [dbo].[Department] d ON d.[Id] = p.[DepartmentId] AND d.[OrganizationId] = p.[OrganizationId]
ORDER BY p.[OrganizationId], p.[DepartmentId];

DECLARE @fill INT = (SELECT COUNT(*) FROM #fill);
DECLARE @result NVARCHAR(40) = CASE WHEN @fill = 0 THEN N'ALREADY_APPLIED' ELSE N'READY' END;
SELECT @result AS RESULT, @fill AS would_fill, (SELECT COUNT(*) FROM @proposed) AS proposed_rows, DB_NAME() AS [database], GETDATE() AS finished_server_time;
