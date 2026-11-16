-- 03_change  one transaction. Expected RESULT = MusicRoomEntMusic_OK (also on a re-run).
-- Refuses to run unless a COPY_ONLY full backup of this database finished in the last 2 hours (see 01_backup + 01b_backup_check).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN until Allan explicitly approves this exact change.
-- Purpose: set Test-WF Music Room 268 AssetTagPrefix to ENT-MUSIC (Q2 i, org 13)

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
    RAISERROR(N'MusicRoomEntMusic NOT RUN: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
    RETURN;
END

DECLARE @org INT = 13;
DECLARE @room INT = 268;
DECLARE @code NVARCHAR(20) = N'ENT-MUSIC';
DECLARE @kind INT = NULL;
DECLARE @current NVARCHAR(20) = NULL;
DECLARE @roomOrg INT = NULL;
DECLARE @active BIT = NULL;
DECLARE @takenBy INT = NULL;

SELECT
    @kind = d.[DepartmentKind],
    @current = NULLIF(LTRIM(RTRIM(d.[AssetTagPrefix])), N''),
    @roomOrg = d.[OrganizationId],
    @active = d.[IsActive]
FROM [dbo].[Department] d
WHERE d.[Id] = @room;

SELECT @takenBy = d.[Id]
FROM [dbo].[Department] d
WHERE d.[IsActive] = 1
  AND d.[Id] <> @room
  AND d.[OrganizationId] = @org
  AND d.[AssetTagPrefix] IS NOT NULL
  AND UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) = @code;

IF @kind IS NULL
BEGIN
    RAISERROR(N'MusicRoomEntMusic NOT RUN: Department 268 was not found.', 16, 1);
    RETURN;
END
IF @roomOrg <> @org OR (@kind <> 2 AND @kind <> 4)
BEGIN
    RAISERROR(N'MusicRoomEntMusic NOT RUN: Department 268 is not Test-WF org 13 Music Room (room or class).', 16, 1);
    RETURN;
END
IF @takenBy IS NOT NULL AND (@current IS NULL OR @current <> @code)
BEGIN
    RAISERROR(N'MusicRoomEntMusic NOT RUN: ENT-MUSIC is already used by another active department in org 13 (id %d).', 16, 1, @takenBy);
    RETURN;
END

DECLARE @updated INT = 0;
BEGIN TRANSACTION;
IF @current IS NULL
BEGIN
    UPDATE [dbo].[Department]
        SET [AssetTagPrefix] = @code
    WHERE [Id] = @room
      AND [OrganizationId] = @org
      AND ([AssetTagPrefix] IS NULL OR LTRIM(RTRIM([AssetTagPrefix])) = N'');
    SET @updated = @@ROWCOUNT;
END
COMMIT TRANSACTION;
SELECT N'MusicRoomEntMusic_OK' AS RESULT, @updated AS updated_rows, @code AS prefix, DB_NAME() AS [database], GETDATE() AS finished_server_time;
