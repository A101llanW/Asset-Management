-- 02_precheck READ-ONLY. Expected RESULT = READY (or ALREADY_APPLIED: skip 03 and run 04_verify).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN until Allan explicitly approves this exact change.
-- Backfill Department.AssetTagPrefix from each room's latest applied rename batch (generic; Test-WF 3 and 4 are the motivating case).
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

IF OBJECT_ID(N'tempdb..#parsed') IS NOT NULL DROP TABLE #parsed;
CREATE TABLE #parsed (
    [OrganizationId] INT NOT NULL,
    [DepartmentId] INT NOT NULL,
    [RoomName] NVARCHAR(200) NULL,
    [BatchId] INT NOT NULL,
    [AppliedAt] DATETIME NOT NULL,
    [Prefix] NVARCHAR(20) NOT NULL
);

INSERT INTO #parsed ([OrganizationId], [DepartmentId], [RoomName], [BatchId], [AppliedAt], [Prefix])
SELECT
    d.[OrganizationId],
    d.[Id],
    d.[Name],
    b.[Id],
    b.[AppliedAt],
    LEFT(al.[NewTag], LEN(al.[NewTag]) - CHARINDEX(N'-', REVERSE(al.[NewTag])))
FROM [dbo].[AssetTagRenameBatch] b
INNER JOIN [dbo].[AssetTagAlias] al ON al.[BatchId] = b.[Id]
INNER JOIN [dbo].[Asset] a ON a.[Id] = al.[AssetId]
INNER JOIN [dbo].[Department] d ON d.[Id] = a.[DepartmentId]
WHERE b.[Status] = N'Applied'
  AND b.[UndoneAt] IS NULL
  AND a.[DepartmentId] IS NOT NULL
  AND (d.[DepartmentKind] = 2 OR d.[DepartmentKind] = 4)
  AND al.[NewTag] IS NOT NULL
  AND CHARINDEX(N'-', al.[NewTag]) > 1
  AND RIGHT(al.[NewTag], CHARINDEX(N'-', REVERSE(al.[NewTag])) - 1) NOT LIKE N'%[^0-9]%'
  AND LEN(LEFT(al.[NewTag], LEN(al.[NewTag]) - CHARINDEX(N'-', REVERSE(al.[NewTag])))) BETWEEN 2 AND 20;

IF OBJECT_ID(N'tempdb..#latest') IS NOT NULL DROP TABLE #latest;
CREATE TABLE #latest (
    [OrganizationId] INT NOT NULL,
    [DepartmentId] INT NOT NULL,
    [LatestAt] DATETIME NOT NULL,
    [LatestBatchId] INT NOT NULL,
    PRIMARY KEY ([OrganizationId], [DepartmentId])
);

INSERT INTO #latest ([OrganizationId], [DepartmentId], [LatestAt], [LatestBatchId])
SELECT p.[OrganizationId], p.[DepartmentId], MAX(p.[AppliedAt]), MAX(p.[BatchId])
FROM #parsed p
INNER JOIN (
    SELECT [OrganizationId], [DepartmentId], MAX([AppliedAt]) AS [LatestAt]
    FROM #parsed
    GROUP BY [OrganizationId], [DepartmentId]
) m ON m.[OrganizationId] = p.[OrganizationId] AND m.[DepartmentId] = p.[DepartmentId] AND m.[LatestAt] = p.[AppliedAt]
GROUP BY p.[OrganizationId], p.[DepartmentId];

-- Keep only rooms whose latest batch used exactly one prefix.
IF OBJECT_ID(N'tempdb..#cand') IS NOT NULL DROP TABLE #cand;
CREATE TABLE #cand (
    [OrganizationId] INT NOT NULL,
    [DepartmentId] INT NOT NULL,
    [RoomName] NVARCHAR(200) NULL,
    [Prefix] NVARCHAR(20) NOT NULL,
    [LatestBatchId] INT NOT NULL,
    PRIMARY KEY ([OrganizationId], [DepartmentId])
);

INSERT INTO #cand ([OrganizationId], [DepartmentId], [RoomName], [Prefix], [LatestBatchId])
SELECT p.[OrganizationId], p.[DepartmentId], MAX(p.[RoomName]), MIN(p.[Prefix]), l.[LatestBatchId]
FROM #parsed p
INNER JOIN #latest l
    ON l.[OrganizationId] = p.[OrganizationId]
   AND l.[DepartmentId] = p.[DepartmentId]
   AND l.[LatestBatchId] = p.[BatchId]
GROUP BY p.[OrganizationId], p.[DepartmentId], l.[LatestBatchId]
HAVING MIN(p.[Prefix]) = MAX(p.[Prefix]);

-- Eligible: room still has no stored initials, prefix not already used by another active unit in the same company,
-- and not claimed by an earlier (lower DepartmentId) eligible room in this same set.
IF OBJECT_ID(N'tempdb..#fill') IS NOT NULL DROP TABLE #fill;
CREATE TABLE #fill (
    [OrganizationId] INT NOT NULL,
    [DepartmentId] INT NOT NULL,
    [RoomName] NVARCHAR(200) NULL,
    [Prefix] NVARCHAR(20) NOT NULL,
    PRIMARY KEY ([OrganizationId], [DepartmentId])
);

INSERT INTO #fill ([OrganizationId], [DepartmentId], [RoomName], [Prefix])
SELECT c.[OrganizationId], c.[DepartmentId], c.[RoomName], c.[Prefix]
FROM #cand c
INNER JOIN [dbo].[Department] d ON d.[Id] = c.[DepartmentId]
WHERE (d.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N'')
  AND NOT EXISTS (
        SELECT 1
        FROM [dbo].[Department] other
        WHERE other.[IsActive] = 1
          AND other.[Id] <> c.[DepartmentId]
          AND (other.[OrganizationId] = c.[OrganizationId] OR (other.[OrganizationId] IS NULL AND c.[OrganizationId] IS NULL) OR other.[OrganizationId] = c.[OrganizationId])
          AND other.[AssetTagPrefix] IS NOT NULL
          AND UPPER(LTRIM(RTRIM(other.[AssetTagPrefix]))) = UPPER(c.[Prefix])
  )
  AND NOT EXISTS (
        SELECT 1
        FROM #cand earlier
        INNER JOIN [dbo].[Department] ed ON ed.[Id] = earlier.[DepartmentId]
        WHERE earlier.[OrganizationId] = c.[OrganizationId]
          AND earlier.[Prefix] = c.[Prefix]
          AND earlier.[DepartmentId] <> c.[DepartmentId]
          AND c.[DepartmentId] > earlier.[DepartmentId]
          AND (ed.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(ed.[AssetTagPrefix])) = N'')
  );

SELECT DB_NAME() AS [database], GETDATE() AS server_time;
SELECT COUNT(*) AS candidate_rooms FROM #cand;
SELECT COUNT(*) AS would_fill FROM #fill;
SELECT c.[OrganizationId], c.[DepartmentId], c.[RoomName], c.[Prefix], c.[LatestBatchId], N'skipped (already set, mixed, or not unique)' AS [note]
FROM #cand c
WHERE NOT EXISTS (SELECT 1 FROM #fill f WHERE f.[DepartmentId] = c.[DepartmentId] AND f.[OrganizationId] = c.[OrganizationId]);
SELECT f.[OrganizationId], f.[DepartmentId], f.[RoomName], f.[Prefix] AS will_set
FROM #fill f
ORDER BY f.[OrganizationId], f.[DepartmentId];

DECLARE @fill INT = (SELECT COUNT(*) FROM #fill);
DECLARE @result NVARCHAR(40) = CASE WHEN @fill = 0 THEN N'ALREADY_APPLIED' ELSE N'READY' END;
SELECT @result AS RESULT, @fill AS would_fill, (SELECT COUNT(*) FROM #cand) AS candidate_rooms, DB_NAME() AS [database], GETDATE() AS finished_server_time;
