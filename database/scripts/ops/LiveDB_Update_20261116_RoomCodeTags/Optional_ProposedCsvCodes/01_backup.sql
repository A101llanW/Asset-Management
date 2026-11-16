-- 01_backup  COPY_ONLY backup.  -- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- Purpose: apply proposed_room_codes_20261113.csv Test-WF org 13 codes to empty unique active rooms (NIS is in Optional_NisAllanCodes)
-- Expected RESULT: BACKUP_OK plus backup_file (and finished_server_time).
-- Folder: SERVERPROPERTY('InstanceDefaultBackupPath'), fallback the default MSSQL Backup folder.
-- Name: AssetManagementModuleDb_pre_ProposedCsvCodes_yyyyMMdd_HHmmss.bak (server time). Never overwrites (NOINIT; refuses a known path).
-- STOP if any error. Do not continue until 01b_backup_check also says BACKUP_OK.
-- DO NOT RUN until Allan explicitly approves this exact change.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'01_backup NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END
DECLARE @folder NVARCHAR(4000) = CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(4000));
IF @folder IS NULL OR LTRIM(RTRIM(@folder)) = N''
    SET @folder = N'C:' + NCHAR(92) + N'Program Files' + NCHAR(92) + N'Microsoft SQL Server' + NCHAR(92) + N'MSSQL15.MSSQLSERVER' + NCHAR(92) + N'MSSQL' + NCHAR(92) + N'Backup';
IF RIGHT(@folder, 1) = NCHAR(92) SET @folder = LEFT(@folder, LEN(@folder) - 1);
DECLARE @stamp NVARCHAR(20) = REPLACE(REPLACE(REPLACE(CONVERT(NVARCHAR(19), GETDATE(), 120), N'-', N''), N':', N''), N' ', N'_');
DECLARE @file NVARCHAR(4000) = @folder + NCHAR(92) + N'AssetManagementModuleDb_pre_ProposedCsvCodes_' + @stamp + N'.bak';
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
DECLARE @db SYSNAME = DB_NAME();
BACKUP DATABASE @db TO DISK = @file WITH COPY_ONLY, CHECKSUM, NOINIT, NOFORMAT, STATS = 10,
    NAME = N'AssetManagementModuleDb COPY_ONLY before apply proposed_room_codes_20261113.csv to empty unique active rooms';
SELECT N'BACKUP_OK' AS RESULT, @db AS [database], @file AS backup_file, GETDATE() AS finished_server_time;
