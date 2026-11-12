-- 02  Migration 113_SystemSettingPlatformNull.  LIVE_RUN_BY_ALLAN.
-- Source: database/scripts/004_Migrations/113_SystemSettingPlatformNull.sql (same statements), plus the guard below.
-- Guard: right database AND a COPY_ONLY full backup of THIS database (script 00) finished in the last 2 hours. Otherwise nothing runs.
-- Run in SSMS or sqlcmd only, NOT the web Sys/Database console: the guard relies on GO batches and SET NOEXEC.
-- Expected result: '113_OK: ...'. If it fails: the transaction rolls back by itself; STOP and see README.
SET NOEXEC OFF;
GO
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
            SET @guardMsg = N'NOT RUN: no COPY_ONLY full backup of ' + DB_NAME() + N' finished in the last 2 hours (msdb.dbo.backupset). Run 00 first.';
    END TRY
    BEGIN CATCH
        SET @guardMsg = N'NOT RUN: cannot read msdb.dbo.backupset to confirm the 00 backup: ' + ERROR_MESSAGE();
    END CATCH
END
IF @guardMsg IS NOT NULL
BEGIN
    RAISERROR(N'%s', 16, 1, @guardMsg);
    SET NOEXEC ON;
END
GO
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
GO
SET NOEXEC OFF;
GO
