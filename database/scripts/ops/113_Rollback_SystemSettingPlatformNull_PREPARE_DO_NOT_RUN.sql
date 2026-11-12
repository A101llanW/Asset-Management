-- 113 ROLLBACK - PREPARED, DO NOT RUN. Not part of the migration set; the migration runner never picks this folder up.
-- Purpose: undo 113_SystemSettingPlatformNull.sql (re-apply NOT NULL on SystemSetting.OrganizationId).
-- ONLY after redeploying a build that does not write platform (NULL org) SystemSetting rows.
-- Refuses while any SystemSetting row has OrganizationId IS NULL (delete those platform rows first; GA4 then falls back
-- to Web.config). Take a COPY_ONLY backup first. To run on purpose: change @Confirm below to N'YES'.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @Confirm NVARCHAR(10) = N'NO';

IF @Confirm IS NULL OR @Confirm <> N'YES'
BEGIN
    RAISERROR (N'113 rollback NOT run: @Confirm is not YES. This script is DO NOT RUN unless you mean it.', 16, 1);
    RETURN;
END

IF EXISTS (SELECT 1 FROM [dbo].[SystemSetting] WHERE [OrganizationId] IS NULL)
BEGIN
    RAISERROR (N'113 rollback NOT run: platform SystemSetting rows still exist (OrganizationId IS NULL). Remove them first.', 16, 1);
    RETURN;
END

BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'UX_SystemSetting_PlatformKey')
    DROP INDEX [UX_SystemSetting_PlatformKey] ON [dbo].[SystemSetting];

IF EXISTS (SELECT 1 FROM sys.columns WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'OrganizationId' AND [is_nullable] = 1)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'FK_SystemSetting_Organization')
        ALTER TABLE [dbo].[SystemSetting] DROP CONSTRAINT [FK_SystemSetting_Organization];
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'IX_SystemSetting_OrganizationId')
        DROP INDEX [IX_SystemSetting_OrganizationId] ON [dbo].[SystemSetting];
    ALTER TABLE [dbo].[SystemSetting] ALTER COLUMN [OrganizationId] INT NOT NULL;
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'IX_SystemSetting_OrganizationId')
    CREATE NONCLUSTERED INDEX [IX_SystemSetting_OrganizationId] ON [dbo].[SystemSetting] ([OrganizationId]);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'FK_SystemSetting_Organization')
    ALTER TABLE [dbo].[SystemSetting] WITH CHECK
    ADD CONSTRAINT [FK_SystemSetting_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]);

DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'113_SystemSettingPlatformNull.sql';

COMMIT TRANSACTION;
PRINT N'113 rollback done: SystemSetting.OrganizationId is NOT NULL again.';
