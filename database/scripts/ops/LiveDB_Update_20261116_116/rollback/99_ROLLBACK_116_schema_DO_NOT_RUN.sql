-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 99_ROLLBACK_116_schema  DO NOT RUN unless Allan decides to undo 116 AND the previous build is live again.
-- The preferred rollback is to RESTORE the 01_backup file with the site stopped (that also undoes everything done
-- after the backup). This script only removes what 116 added: section links, sections, the column,
-- FK, indexes and table, and the history row. It does NOT bring back a deleted unit (for example live 1614) or old
-- names (restore the backup for that).
-- Safety: edit @confirm to N'YES' before running. Expected RESULT: ROLLBACK_116_OK.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'99_rollback NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
DECLARE @confirm NVARCHAR(10) = N'NO';
IF @confirm <> N'YES'
BEGIN
    RAISERROR(N'99_rollback NOT RUN: set @confirm to YES first (and only after the previous build is live).', 16, 1);
    RETURN;
END
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Department', N'SectionId') IS NOT NULL
    EXEC (N'UPDATE [dbo].[Department] SET [SectionId] = NULL WHERE [SectionId] IS NOT NULL;');
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Department_OrganizationSection')
    ALTER TABLE [dbo].[Department] DROP CONSTRAINT [FK_Department_OrganizationSection];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.Department') AND [name] = N'IX_Department_Org_SectionId')
    DROP INDEX [IX_Department_Org_SectionId] ON [dbo].[Department];
IF COL_LENGTH(N'dbo.Department', N'SectionId') IS NOT NULL
    ALTER TABLE [dbo].[Department] DROP COLUMN [SectionId];
-- The two Section Head stage roles are left in place (no permissions; approval setups may still point at them).
IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NOT NULL
    DROP TABLE [dbo].[OrganizationSection];
DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'116_OrganizationSection.sql';
COMMIT TRANSACTION;
SELECT CASE WHEN OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL AND COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
            THEN N'ROLLBACK_116_OK' ELSE N'ROLLBACK_116_INCOMPLETE' END AS RESULT,
    (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [Name] IN (N'Section Head', N'Section Head (incl. person requests)')) AS stage_roles_left;
