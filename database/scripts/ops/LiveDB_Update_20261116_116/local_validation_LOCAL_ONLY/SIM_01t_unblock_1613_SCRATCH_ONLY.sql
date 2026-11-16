-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- SIM_01t_unblock_1613  LOCAL SCRATCH COPY ONLY (AssetManagementModuleDb_Scratch116*). NEVER on live, never on the dev DB.
-- Not a kit step and not approved for any real database. On the scratch copy only, it removes what makes 03t refuse
-- for Test-WF unit 1613 'ZZ-QA3-Grade-1' so the 03t delete path (and 02c / 03c after it) can be exercised:
--   * its child units (ParentDepartmentId = 1613) become top-level (ParentDepartmentId NULL);
--   * Bak_SmokeDept_20261027 rows with ParentDepartmentId = 1613 get NULL.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb[_]Scratch116%'
BEGIN
    RAISERROR(N'SIM_01t NOT RUN: scratch database only.', 16, 1);
    RETURN;
END
DECLARE @children INT = 0, @bak INT = 0;
BEGIN TRANSACTION;
UPDATE [dbo].[Department] SET [ParentDepartmentId] = NULL WHERE [ParentDepartmentId] = 1613 AND [OrganizationId] = 13;
SET @children = @@ROWCOUNT;
IF OBJECT_ID(N'dbo.Bak_SmokeDept_20261027', N'U') IS NOT NULL
BEGIN
    EXEC sp_executesql N'UPDATE [dbo].[Bak_SmokeDept_20261027] SET [ParentDepartmentId] = NULL WHERE [ParentDepartmentId] = 1613; SET @n = @@ROWCOUNT;', N'@n INT OUTPUT', @n = @bak OUTPUT;
END
COMMIT TRANSACTION;
SELECT N'SIM_UNBLOCK_OK' AS RESULT, @children AS child_units_detached, @bak AS bak_rows_set_null;
