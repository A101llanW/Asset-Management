-- 01  Pre-checks.  READ-ONLY (only SELECTs).  LIVE_RUN_BY_ALLAN.
-- Reports what is already on the database before migration 115.
-- RESULT = READY            run 02.
-- RESULT = ALREADY_APPLIED  115 is already there; 02 would be a harmless no-op; run 09 only.
-- RESULT = STOP_*           do not continue; see README "If something fails".
SET NOCOUNT ON;

SELECT DB_NAME() AS [database], @@SERVERNAME AS [server], SYSUTCDATETIME() AS checked_utc;

SELECT [Id], [ScriptName], [AppliedAt], [AppliedBy]
FROM [dbo].[SchemaMigrationHistory]
WHERE [ScriptName] LIKE N'11[0-9][_]%' OR [ScriptName] LIKE N'094[_]%' OR [ScriptName] LIKE N'105[_]%'
ORDER BY [Id];

DECLARE @h115 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql') THEN 1 ELSE 0 END;
DECLARE @t115 BIT = CASE WHEN OBJECT_ID(N'dbo.ApprovalReminderSentLog', N'U') IS NULL THEN 0 ELSE 1 END;
DECLARE @p115 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints') THEN 1 ELSE 0 END;
DECLARE @h094 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'094_OrganizationSmtpSettings.sql') THEN 1 ELSE 0 END;
DECLARE @h105 BIT = CASE WHEN EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'105_LabelPrintBatchLog.sql') THEN 1 ELSE 0 END;

DECLARE @backupOk BIT = 0;
BEGIN TRY
    IF EXISTS (SELECT 1 FROM msdb.dbo.backupset b
               WHERE b.[database_name] = DB_NAME() AND b.[type] = 'D' AND b.[is_copy_only] = 1
                 AND b.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE()))
        SET @backupOk = 1;
END TRY
BEGIN CATCH
    SET @backupOk = 0;
END CATCH

SELECT N'115 history row' AS [check], CASE @h115 WHEN 1 THEN N'present' ELSE N'absent' END AS [state], N'absent (before 02)' AS expected
UNION ALL SELECT N'ApprovalReminderSentLog table', CASE @t115 WHEN 1 THEN N'present' ELSE N'absent' END, N'absent (before 02)'
UNION ALL SELECT N'Reports.LabelPrints permission', CASE @p115 WHEN 1 THEN N'present' ELSE N'absent' END, N'absent (before 02)'
UNION ALL SELECT N'094 OrganizationSmtpSettings (info: needed for company SMTP on live)', CASE @h094 WHEN 1 THEN N'present' ELSE N'ABSENT' END, N'present recommended'
UNION ALL SELECT N'105 LabelPrintBatchLog (info: print logging already on the build)', CASE @h105 WHEN 1 THEN N'present' ELSE N'ABSENT' END, N'present recommended'
UNION ALL SELECT N'COPY_ONLY full backup in the last 2 hours (00)', CASE @backupOk WHEN 1 THEN N'yes' ELSE N'NO' END, N'yes (run 00 first)';

SELECT CASE
    WHEN @h115 = 1 AND @t115 = 1 AND @p115 = 1 THEN N'ALREADY_APPLIED'
    WHEN @h115 = 1 OR @t115 = 1 OR @p115 = 1 THEN N'STOP_115_PARTIAL'
    WHEN @backupOk = 0 THEN N'STOP_NO_BACKUP'
    ELSE N'READY' END AS [RESULT];