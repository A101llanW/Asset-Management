-- PREPARE ONLY. Do not run without approval.
-- Rollback for 119_Feedback.sql after redeploying a build without Help and Feedback.
SET NOCOUNT ON;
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
