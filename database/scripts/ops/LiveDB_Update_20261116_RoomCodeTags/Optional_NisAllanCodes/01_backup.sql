-- 01_backup  COPY_ONLY backup.  Expected RESULT: BACKUP_OK plus backup_file (and finished_server_time).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN the change script until Allan explicitly approves this exact change.
-- Script prep only until that approval. STAGED ONLY. Nothing on live, nothing on the real local DB, until then.
-- Purpose: set NIS org 21 Department.AssetTagPrefix to Allan's chosen bare room codes (77 rooms).
-- Folder: SERVERPROPERTY('InstanceDefaultBackupPath'), fallback the default MSSQL Backup folder.
-- Name: AssetManagementModuleDb_pre_NisAllanCodes_yyyyMMdd_HHmmss.bak (server time). Never overwrites (NOINIT; refuses a known path).
-- STOP if any error. Do not continue until 01b_backup_check also says BACKUP_OK.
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
DECLARE @file NVARCHAR(4000) = @folder + NCHAR(92) + N'AssetManagementModuleDb_pre_NisAllanCodes_' + @stamp + N'.bak';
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
    NAME = N'AssetManagementModuleDb COPY_ONLY before apply Allan NIS org 21 bare room codes (Optional_NisAllanCodes)';
SELECT N'BACKUP_OK' AS RESULT, @db AS [database], @file AS backup_file, GETDATE() AS finished_server_time;
