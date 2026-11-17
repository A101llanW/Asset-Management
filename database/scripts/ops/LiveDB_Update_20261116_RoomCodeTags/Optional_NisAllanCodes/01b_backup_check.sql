-- 01b_backup_check  READ-ONLY msdb check of the section backup.
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN the change script until Allan explicitly approves this exact change.
-- Script prep only until that approval. STAGED ONLY. Nothing on live, nothing on the real local DB, until then.
-- Replaces RESTORE VERIFYONLY (the console login may not be allowed to run it).
-- Expected RESULT: BACKUP_OK (is_copy_only=1, has_backup_checksums=1, is_damaged=0, finished in the last 2 hours,
-- file name AssetManagementModuleDb_pre_NisAllanCodes_*.bak).
-- STOP if RESULT starts with STOP_ or there is no row.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'01b_backup_check NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END
SELECT TOP 1
    CASE WHEN bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1 AND bs.[is_damaged] = 0
              AND bs.[backup_finish_date] IS NOT NULL AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
              AND bs.[backup_start_date] >= (SELECT d.[create_date] FROM sys.databases d WHERE d.[name] = DB_NAME())
         THEN N'BACKUP_OK'
         WHEN bs.[backup_finish_date] IS NOT NULL AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE()) THEN N'STOP_BACKUP_NOT_VALID'
         WHEN bs.[backup_finish_date] IS NOT NULL THEN N'STOP_OLDER_THAN_2H_RUN_BACKUP_AGAIN'
         ELSE N'STOP_BACKUP_NOT_VALID' END AS RESULT,
    bs.[backup_set_id], bs.[name], bs.[database_name], bs.[backup_start_date], bs.[backup_finish_date],
    bs.[is_copy_only], bs.[has_backup_checksums], bs.[is_damaged],
    CAST(bs.[backup_size] / 1048576.0 AS DECIMAL(10,1)) AS size_mb, bmf.[physical_device_name] AS backup_file
FROM msdb.dbo.backupset bs
JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D'
  AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + N'AssetManagementModuleDb[_]pre[_]NisAllanCodes[_]%.bak'
ORDER BY bs.[backup_finish_date] DESC;
