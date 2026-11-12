-- 115 ROLLBACK - PREPARED, DO NOT RUN. Not part of the migration set; the migration runner never picks this folder up.
-- Purpose: undo 115_LabelPrintReportAndApprovalReminders.sql. ONLY after the previous build (without the printed-label
--   report and reminder worker) is live again.
-- Effect: ApprovalReminderSentLog rows are LOST (who was reminded, and when). AuditLog label-print rows, LabelPrintBatch
--   rows and OrganizationSmtpSettings are untouched. Reports.LabelPrints is removed from every role.
-- Take a COPY_ONLY backup first.
-- To run on purpose: sqlcmd -E -S <server> -i this_file.sql -v DbName="<database>" ConfirmRollback="YES"
:on error exit
-- DbName and ConfirmRollback are NOT :setvar'd on purpose (a :setvar would override -v). If either is missing sqlcmd stops
-- with "scripting variable not defined". SSMS (SQLCMD Mode): add  :setvar DbName "..."  and  :setvar ConfirmRollback "YES"  above.
IF N'$(ConfirmRollback)' <> N'YES'
BEGIN
    RAISERROR (N'115 rollback NOT run: ConfirmRollback is not YES. This script is DO NOT RUN unless you mean it.', 16, 1);
    SET NOEXEC ON;
END
GO
USE [$(DbName)];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF LEFT(N'$(DbName)', 2) = N'$' + N'(' OR LEFT(N'$(ConfirmRollback)', 2) = N'$' + N'('
BEGIN
    RAISERROR (N'115 rollback NOT run: sqlcmd variables DbName / ConfirmRollback were not substituted (use sqlcmd -v or SSMS SQLCMD Mode).', 16, 1);
    RETURN;
END
IF N'$(ConfirmRollback)' <> N'YES' OR DB_NAME() <> N'$(DbName)'
BEGIN
    RAISERROR (N'115 rollback NOT run: ConfirmRollback is not YES or the current database is not $(DbName).', 16, 1);
    RETURN;
END
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.ApprovalReminderSentLog', N'U') IS NOT NULL
    DROP TABLE [dbo].[ApprovalReminderSentLog];
DELETE rp FROM [dbo].[RolePermission] rp
    JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
    WHERE p.[Code] = N'Reports.LabelPrints';
DELETE FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints';
DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql';
COMMIT TRANSACTION;
PRINT N'115 rollback done.';
GO
SET NOEXEC OFF;