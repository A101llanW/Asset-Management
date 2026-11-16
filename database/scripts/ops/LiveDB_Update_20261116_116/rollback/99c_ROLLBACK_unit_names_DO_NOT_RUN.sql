-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 99c_ROLLBACK_unit_names  DO NOT RUN unless Allan decides to undo step 03c only.
-- Puts back the exact old unit names and descriptions recorded by 03c (AuditLog Migration116.UnitNames.Name /
-- .Description), only where the unit still has the 03c value (later hand edits are kept). Codes and tags were never
-- changed. The full rollback of 116 is still: stop the site and restore the 01_backup .bak.
-- Safety: edit @confirm to N'YES' before running. Expected RESULT: ROLLBACK_UNIT_NAMES_OK.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'99c_rollback NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
DECLARE @confirm NVARCHAR(10) = N'NO';
IF @confirm <> N'YES'
BEGIN
    RAISERROR(N'99c_rollback NOT RUN: set @confirm to YES first.', 16, 1);
    RETURN;
END
DECLARE @keep TABLE ([Id] INT PRIMARY KEY, [OrganizationId] INT NOT NULL, [Name] NVARCHAR(400) NOT NULL);
INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES (1611, 13, N'ZZ-QA3-Class-1S'), (1613, 13, N'ZZ-QA3-Grade-1'), (1614, 13, N'ZZ-QA3-Class-1Q'), (1615, 13, N'ZZ-QA3-Class-1R');
DECLARE @now DATETIME = GETUTCDATE(), @names INT = 0, @descs INT = 0;
BEGIN TRANSACTION;
UPDATE d SET d.[Name] = a.[OldValues], d.[UpdatedAt] = @now
FROM [dbo].[Department] d JOIN [dbo].[AuditLog] a ON a.[Action] = N'Migration116.UnitNames.Name' AND TRY_CAST(a.[EntityId] AS INT) = d.[Id]
WHERE d.[Name] = a.[NewValues] AND a.[OldValues] IS NOT NULL AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]);
SET @names = @@ROWCOUNT;
UPDATE d SET d.[Description] = a.[OldValues], d.[UpdatedAt] = @now
FROM [dbo].[Department] d JOIN [dbo].[AuditLog] a ON a.[Action] = N'Migration116.UnitNames.Description' AND TRY_CAST(a.[EntityId] AS INT) = d.[Id]
WHERE ISNULL(d.[Description], N'') = ISNULL(a.[NewValues], N'') AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name]);
SET @descs = @@ROWCOUNT;
INSERT INTO [dbo].[AuditLog] ([ActorUserId], [Action], [EntityType], [EntityId], [OldValues], [NewValues], [Timestamp], [CreatedAt], [IsActive], [OrganizationId])
VALUES (LEFT(N'migration116:' + SUSER_SNAME(), 256), N'Migration116.UnitNames.Rollback', N'Department', NULL, NULL,
    N'Names=' + CAST(@names AS NVARCHAR(10)) + N';Descriptions=' + CAST(@descs AS NVARCHAR(10)), @now, @now, 1, NULL);
-- The per-company markers go, so 02c / 03c can be used again later.
UPDATE [dbo].[AuditLog] SET [Action] = N'Migration116.UnitNames.RolledBack' WHERE [Action] = N'Migration116.UnitNames';
-- The per-row rows are marked too (they keep the old / new text), so a later 03c / 04c counts only its own rows.
UPDATE [dbo].[AuditLog] SET [Action] = [Action] + N'.RolledBack' WHERE [Action] IN (N'Migration116.UnitNames.Name', N'Migration116.UnitNames.Description');
COMMIT TRANSACTION;
SELECT N'ROLLBACK_UNIT_NAMES_OK' AS RESULT, @names AS names_restored, @descs AS descriptions_restored;
