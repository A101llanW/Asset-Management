-- 03_change  one transaction. Expected RESULT = RoomCodeBackfill_OK (also on a re-run).
-- Refuses to run unless a COPY_ONLY full backup of this database finished in the last 2 hours (see 01_backup + 01b_backup_check).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN until Allan explicitly approves this exact change.
-- Purpose: backfill Department.AssetTagPrefix from latest applied rename batches (generic for any company)

DECLARE @guardMsg NVARCHAR(2000) = NULL;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
    SET @guardMsg = N'NOT RUN: connect to the AssetManagementModuleDb database first (current database: ' + DB_NAME() + N').';
ELSE
BEGIN
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM msdb.dbo.backupset b
                       WHERE b.[database_name] = DB_NAME() AND b.[type] = 'D' AND b.[is_copy_only] = 1
                         AND b.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
                         AND b.[backup_start_date] >= (SELECT d.[create_date] FROM sys.databases d WHERE d.[name] = DB_NAME()))
            SET @guardMsg = N'NOT RUN: no COPY_ONLY full backup of ' + DB_NAME() + N' finished in the last 2 hours (msdb.dbo.backupset). Run 01_backup + 01b_backup_check first.';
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
    RAISERROR(N'RoomCodeBackfill NOT RUN: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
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

DECLARE @filled INT = 0;
BEGIN TRANSACTION;
UPDATE d
    SET d.[AssetTagPrefix] = f.[Prefix]
FROM [dbo].[Department] d
INNER JOIN #fill f ON f.[DepartmentId] = d.[Id]
WHERE (d.[AssetTagPrefix] IS NULL OR LTRIM(RTRIM(d.[AssetTagPrefix])) = N'');
SET @filled = @@ROWCOUNT;
COMMIT TRANSACTION;
SELECT N'RoomCodeBackfill_OK' AS RESULT, @filled AS filled_rooms, DB_NAME() AS [database], GETDATE() AS finished_server_time;
