-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- 03a_schema_116  CHANGE (one transaction).  Same as 004_Migrations/116_OrganizationSection.sql plus the backup guard.
-- Expected RESULT: 116_SCHEMA_OK.
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @currentDb SYSNAME = DB_NAME();
    RAISERROR(N'03a NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @currentDb);
    RETURN;
END
IF NOT EXISTS (
    SELECT 1 FROM msdb.dbo.backupset bs
    JOIN msdb.dbo.backupmediafamily bmf ON bmf.[media_set_id] = bs.[media_set_id]
    WHERE bs.[database_name] = DB_NAME() AND bs.[type] = 'D' AND bs.[is_copy_only] = 1 AND bs.[has_backup_checksums] = 1
      AND bs.[is_damaged] = 0 AND bs.[backup_finish_date] >= DATEADD(HOUR, -2, GETDATE())
      AND bmf.[physical_device_name] LIKE N'%' + NCHAR(92) + DB_NAME() + N'[_]pre[_]116[_]%.bak')
BEGIN
    RAISERROR(N'03a NOT RUN: no verified COPY_ONLY pre_116 backup of this database finished in the last 2 hours. Run 01_backup and 01b_backup_check first.', 16, 1);
    RETURN;
END
-- 116_OrganizationSection.sql  (company-managed sections, Allan 2026-11-16)
-- Console-safe batch: one batch, no GO, ends in a one-row RESULT. Also runs in SSMS / sqlcmd.
-- What it does (additive, idempotent, every step guarded; no existing row, tag, asset or approval is changed):
--   1. dbo.OrganizationSection: one row per section or sub-group (one level deep) of a company.
--      Code / Name unique per company. (Id, OrganizationId) is unique so that every link to a section is a
--      composite foreign key that can never point at another company's section.
--      FK_OrganizationSection_Parent (ParentSectionId, OrganizationId) -> same company only.
--      Head / deputy -> Users(Id). Visibility and approval flags default to 0 (off, head-only).
--      CK_OrganizationSection_SubGroupNoOwnSettings: a sub-group has no head / deputy / flags / tag prefix of its own.
--   2. Department.SectionId INT NULL (NULL = school-wide) + FK_Department_OrganizationSection
--      (SectionId, OrganizationId) -> OrganizationSection(Id, OrganizationId) + IX_Department_Org_SectionId.
--   3. SchemaMigrationHistory row.
-- Every company starts with ZERO sections (the section UI stays hidden). Company data (for example NIS) is a
-- separate, per-database kit: database/scripts/ops/LiveDB_Update_20261116_116.
-- The old Department.Section / PrepHeadUserId / SeniorHeadUserId / KgHeadUserId columns are left in place
-- (no longer read by the code); dropping them is a later, separate migration.
-- Must run BEFORE the matching build is published (the Department map reads SectionId).
-- Rollback: database/scripts/ops/LiveDB_Update_20261116_116/rollback/99_ROLLBACK_116_schema_DO_NOT_RUN.sql
-- (only after the previous build is back), or restore the pre-116 backup with the site stopped.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.Department', N'U') IS NULL OR OBJECT_ID(N'dbo.Users', N'U') IS NULL OR OBJECT_ID(N'dbo.Organization', N'U') IS NULL
BEGIN
    RAISERROR (N'116 NOT run: dbo.Department / dbo.Users / dbo.Organization missing.', 16, 1);
    RETURN;
END

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[OrganizationSection]
    (
        [Id] INT IDENTITY(1, 1) NOT NULL CONSTRAINT [PK_OrganizationSection] PRIMARY KEY CLUSTERED,
        [OrganizationId] INT NOT NULL,
        [ParentSectionId] INT NULL,
        [Code] NVARCHAR(20) NOT NULL,
        [Name] NVARCHAR(100) NOT NULL,
        [DisplayOrder] INT NOT NULL CONSTRAINT [DF_OrganizationSection_DisplayOrder] DEFAULT (0),
        [TagPrefix] NVARCHAR(20) NULL,
        [HeadUserId] NVARCHAR(128) NULL,
        [DeputyHeadUserId] NVARCHAR(128) NULL,
        [HeadSeesAllAssets] BIT NOT NULL CONSTRAINT [DF_OrganizationSection_HeadSeesAll] DEFAULT (0),
        [DeputySeesAllAssets] BIT NOT NULL CONSTRAINT [DF_OrganizationSection_DeputySeesAll] DEFAULT (0),
        [DeputyMayApproveWhenHeadAway] BIT NOT NULL CONSTRAINT [DF_OrganizationSection_DeputyMayApprove] DEFAULT (0),
        [HeadIsAway] BIT NOT NULL CONSTRAINT [DF_OrganizationSection_HeadIsAway] DEFAULT (0),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_OrganizationSection_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_OrganizationSection_IsActive] DEFAULT (1),
        CONSTRAINT [UQ_OrganizationSection_Id_Org] UNIQUE NONCLUSTERED ([Id], [OrganizationId]),
        CONSTRAINT [FK_OrganizationSection_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [FK_OrganizationSection_Parent] FOREIGN KEY ([ParentSectionId], [OrganizationId]) REFERENCES [dbo].[OrganizationSection]([Id], [OrganizationId]),
        CONSTRAINT [FK_OrganizationSection_HeadUser] FOREIGN KEY ([HeadUserId]) REFERENCES [dbo].[Users]([Id]),
        CONSTRAINT [FK_OrganizationSection_DeputyUser] FOREIGN KEY ([DeputyHeadUserId]) REFERENCES [dbo].[Users]([Id]),
        CONSTRAINT [CK_OrganizationSection_NotOwnParent] CHECK ([ParentSectionId] IS NULL OR [ParentSectionId] <> [Id])
    );
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.OrganizationSection') AND [name] = N'UX_OrganizationSection_Org_Code')
BEGIN
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX [UX_OrganizationSection_Org_Code] ON [dbo].[OrganizationSection] ([OrganizationId], [Code]);');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.OrganizationSection') AND [name] = N'UX_OrganizationSection_Org_Name')
BEGIN
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX [UX_OrganizationSection_Org_Name] ON [dbo].[OrganizationSection] ([OrganizationId], [Name]);');
END

-- Sub-groups (ParentSectionId set) are grouping / filtering only (Allan 2026-11-16): no head, deputy, approval,
-- visibility or tag prefix of their own; the parent section's apply. Added separately so a database that already
-- has the table gets it too (WITH CHECK: refuses if an existing sub-group carries such a value).
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [parent_object_id] = OBJECT_ID(N'dbo.OrganizationSection') AND [name] = N'CK_OrganizationSection_SubGroupNoOwnSettings')
BEGIN
    EXEC (N'ALTER TABLE [dbo].[OrganizationSection] WITH CHECK ADD CONSTRAINT [CK_OrganizationSection_SubGroupNoOwnSettings] CHECK ([ParentSectionId] IS NULL OR ([HeadUserId] IS NULL AND [DeputyHeadUserId] IS NULL AND [TagPrefix] IS NULL AND [HeadSeesAllAssets] = 0 AND [DeputySeesAllAssets] = 0 AND [DeputyMayApproveWhenHeadAway] = 0 AND [HeadIsAway] = 0));');
END

IF COL_LENGTH(N'dbo.Department', N'SectionId') IS NULL
BEGIN
    ALTER TABLE [dbo].[Department] ADD [SectionId] INT NULL;
END

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'dbo.Department') AND [name] = N'FK_Department_OrganizationSection')
BEGIN
    -- Dynamic SQL: the column may have been added in this same batch.
    EXEC (N'ALTER TABLE [dbo].[Department] WITH CHECK ADD CONSTRAINT [FK_Department_OrganizationSection] FOREIGN KEY ([SectionId], [OrganizationId]) REFERENCES [dbo].[OrganizationSection]([Id], [OrganizationId]);');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.Department') AND [name] = N'IX_Department_Org_SectionId')
BEGIN
    EXEC (N'CREATE NONCLUSTERED INDEX [IX_Department_Org_SectionId] ON [dbo].[Department] ([OrganizationId], [SectionId]);');
END

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'116_OrganizationSection.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'116_OrganizationSection.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;

SELECT
    CASE WHEN OBJECT_ID(N'dbo.OrganizationSection', N'U') IS NOT NULL
              AND COL_LENGTH(N'dbo.Department', N'SectionId') IS NOT NULL
              AND EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Department_OrganizationSection' AND [is_not_trusted] = 0)
              AND EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_OrganizationSection_SubGroupNoOwnSettings' AND [is_not_trusted] = 0)
              AND EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'116_OrganizationSection.sql')
         THEN N'116_SCHEMA_OK' ELSE N'116_SCHEMA_INCOMPLETE' END AS RESULT,
    (SELECT COUNT(*) FROM sys.foreign_keys WHERE [name] LIKE N'FK[_]OrganizationSection[_]%' OR [name] = N'FK_Department_OrganizationSection') AS foreign_keys,
    (SELECT COUNT(*) FROM sys.indexes WHERE [name] IN (N'UX_OrganizationSection_Org_Code', N'UX_OrganizationSection_Org_Name', N'IX_Department_Org_SectionId')) AS indexes;
