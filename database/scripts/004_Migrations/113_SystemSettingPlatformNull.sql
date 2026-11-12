-- 113 (GA4 SuperAdmin setting, 2026-11-12): allow platform SystemSetting rows (OrganizationId NULL).
-- Why: migration 009 made SystemSetting.OrganizationId NOT NULL, which blocks PlatformSettingsService (platform email
-- settings and the SuperAdmin GA4 setting Ga4Enabled / Ga4MeasurementId) from saving OrganizationId IS NULL rows.
-- What it does (additive, idempotent; no row is changed, nothing is seeded):
--   1. Drop FK_SystemSetting_Organization and the plain index IX_SystemSetting_OrganizationId if present
--      (SQL Server refuses ALTER COLUMN while they depend on the column).
--   2. ALTER OrganizationId to INT NULL (only if it is still NOT NULL).
--   3. Re-create IX_SystemSetting_OrganizationId (same single column) and FK_SystemSetting_Organization
--      (WITH CHECK; NULL is allowed by a foreign key).
--   4. SchemaMigrationHistory row.
-- Tenant SystemSetting rows are untouched. No filtered index (keeps older sqlcmd scripts working); the app's upsert
-- takes UPDLOCK/HOLDLOCK so a platform key is not inserted twice.
-- Run in SSMS or sqlcmd. Rollback: database/scripts/ops/113_Rollback_SystemSettingPlatformNull_PREPARE_DO_NOT_RUN.sql
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

IF COL_LENGTH(N'dbo.SystemSetting', N'OrganizationId') IS NULL
BEGIN
    RAISERROR (N'113 NOT run: SystemSetting.OrganizationId column missing.', 16, 1);
    RETURN;
END

BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM sys.columns WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'OrganizationId' AND [is_nullable] = 0)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'FK_SystemSetting_Organization')
        ALTER TABLE [dbo].[SystemSetting] DROP CONSTRAINT [FK_SystemSetting_Organization];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'IX_SystemSetting_OrganizationId')
        DROP INDEX [IX_SystemSetting_OrganizationId] ON [dbo].[SystemSetting];

    ALTER TABLE [dbo].[SystemSetting] ALTER COLUMN [OrganizationId] INT NULL;
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'IX_SystemSetting_OrganizationId')
    CREATE NONCLUSTERED INDEX [IX_SystemSetting_OrganizationId] ON [dbo].[SystemSetting] ([OrganizationId]);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'dbo.SystemSetting') AND [name] = N'FK_SystemSetting_Organization')
    ALTER TABLE [dbo].[SystemSetting] WITH CHECK
    ADD CONSTRAINT [FK_SystemSetting_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]);

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'113_SystemSettingPlatformNull.sql')
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'113_SystemSettingPlatformNull.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());

COMMIT TRANSACTION;
PRINT N'113_OK: SystemSetting.OrganizationId is nullable for platform settings; index and FK present.';
