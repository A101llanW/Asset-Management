-- PREPARE ONLY. Do not run without approval.
-- Rollback for 119_Feedback.sql after redeploying a build without Help and Feedback.
-- To run on purpose: sqlcmd -E -S <server> -i this_file.sql -v DbName="<database>" ConfirmRollback="YES"
:on error exit
-- DbName and ConfirmRollback are NOT :setvar'd on purpose (a :setvar would override -v). If either is missing sqlcmd stops
-- with "scripting variable not defined". SSMS (SQLCMD Mode): add  :setvar DbName "..."  and  :setvar ConfirmRollback "YES"  above.
IF N'$(ConfirmRollback)' <> N'YES'
BEGIN
    RAISERROR (N'119 rollback NOT run: ConfirmRollback is not YES. This script is DO NOT RUN unless you mean it.', 16, 1);
    SET NOEXEC ON;
END
GO
USE [$(DbName)];
GO
SET NOCOUNT ON;
-- Guard repeated INSIDE the drop batch (see 110 rollback): unsubstituted variables stay literal "$(...)",
-- never equal YES / DB_NAME(), so the batch stops here. N'$' + N'(' avoids sqlcmd treating the check itself as a variable.
IF LEFT(N'$(DbName)', 2) = N'$' + N'(' OR LEFT(N'$(ConfirmRollback)', 2) = N'$' + N'('
BEGIN
    RAISERROR (N'119 rollback NOT run: sqlcmd variables DbName / ConfirmRollback were not substituted (use sqlcmd -v or SSMS SQLCMD Mode).', 16, 1);
    RETURN;
END
IF N'$(ConfirmRollback)' <> N'YES' OR DB_NAME() <> N'$(DbName)'
BEGIN
    RAISERROR (N'119 rollback NOT run: ConfirmRollback is not YES or the current database is not $(DbName).', 16, 1);
    RETURN;
END
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.FeedbackMessage', N'U') IS NOT NULL
BEGIN
    DROP TABLE [dbo].[FeedbackMessage];
END

IF OBJECT_ID(N'dbo.Feedback', N'U') IS NOT NULL
BEGIN
    DROP TABLE [dbo].[Feedback];
END

DELETE FROM [dbo].[SystemSetting] WHERE [SettingKey] = N'FeedbackAlertEmail' AND [OrganizationId] IS NULL;
DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'119_Feedback.sql';

COMMIT TRANSACTION;
GO
SET NOEXEC OFF;
GO
