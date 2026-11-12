-- 02  Migration 114_AssetSubTypeLink (linked items).  LIVE_RUN_BY_ALLAN.
-- Source: database/scripts/004_Migrations/114_AssetSubTypeLink.sql (same statements), plus the guard below.
-- Guard: right database AND a COPY_ONLY full backup of THIS database (script 00) finished in the last 2 hours
-- (msdb.dbo.backupset, taken after the database was created/restored). Otherwise nothing runs.
-- Run in SSMS or sqlcmd only, NOT the web Sys/Database console: the guard relies on GO batches and SET NOEXEC.
-- Expected result: '114 done: ...'  If it fails: the transaction rolls back by itself; STOP and see README.
SET NOEXEC OFF;
GO
DECLARE @guardMsg NVARCHAR(2000) = NULL;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
    SET @guardMsg = N'NOT RUN: connect to the AssetManagementModuleDb database first (current database: ' + DB_NAME() + N').';
ELSE IF OBJECT_ID(N'dbo.AssetSubType', N'U') IS NULL OR OBJECT_ID(N'dbo.Permission', N'U') IS NULL
    SET @guardMsg = N'NOT RUN: dbo.AssetSubType / dbo.Permission missing on ' + DB_NAME() + N' (wrong database?).';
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
-- 114 (linked items, Allan 2026-11-09): link sub-types of the SAME asset type that are "the same thing" under different
-- names (e.g. Senior "Student chair (Plastic)" and the KG/Prep assistant teacher chair), so reports, the grouped asset
-- list and search can count them together, and requisitions can hint at linked stock.
-- What it does (additive and idempotent; no existing row, asset, sub-type or tag is changed):
--   1. dbo.AssetSubTypeLinkGroup  (one linked item: company, asset type, report name, who created it).
--   2. dbo.AssetSubTypeLinkMember (one sub-type in a linked item; company, group, type, sub-type).
--   3. UX_AssetSubType_Id_Type (Id, AssetTypeId) on dbo.AssetSubType: unique (Id is already unique), only so the member
--      FK below can prove the member's type. Does not change any row.
--   4. DB guards: a member's AssetTypeId must equal its group's AND its sub-type's (composite FKs), so a linked item never
--      mixes types (and therefore never mixes categories); a sub-type is in at most one linked item
--      (UX_AssetSubTypeLinkMember_SubType); the report name is unique per company among active linked items
--      (UX_AssetSubTypeLinkGroup_Org_ReportName). Member and group share the company (composite FK incl. OrganizationId).
--   5. Permission Catalog.LinkItems (module Assets), granted to every system "Company Admin" role (like 099).
--      Other roles get it by ticking it on the Roles screen.
--   6. SchemaMigrationHistory row.
-- The code checks that both tables exist before it uses them, so this may run before or after the matching build is
-- published (until it runs, the Linked items screen says it is not available and reports behave as before).
-- Idempotent: every step is guarded; re-running is a no-op.
-- Rollback: database/scripts/ops/114_Rollback_AssetSubTypeLink_PREPARE_DO_NOT_RUN.sql (drops the two tables, the index
-- and the permission; loses the linked items only).
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.AssetSubType', N'U') IS NULL OR OBJECT_ID(N'dbo.AssetType', N'U') IS NULL
   OR OBJECT_ID(N'dbo.Organization', N'U') IS NULL OR OBJECT_ID(N'dbo.Permission', N'U') IS NULL
BEGIN
    RAISERROR (N'114 NOT run: dbo.AssetSubType / AssetType / Organization / Permission missing (wrong database?).', 16, 1);
    RETURN;
END

BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubType') AND [name] = N'UX_AssetSubType_Id_Type')
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX [UX_AssetSubType_Id_Type] ON [dbo].[AssetSubType] ([Id], [AssetTypeId]);
END

IF OBJECT_ID(N'dbo.AssetSubTypeLinkGroup', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AssetSubTypeLinkGroup] (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AssetSubTypeLinkGroup] PRIMARY KEY,
        [OrganizationId] INT NOT NULL,
        [AssetTypeId] INT NOT NULL,
        [ReportName] NVARCHAR(200) NOT NULL,
        [CreatedById] NVARCHAR(128) NULL,
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_AssetSubTypeLinkGroup_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_AssetSubTypeLinkGroup_IsActive] DEFAULT (1),
        CONSTRAINT [FK_AssetSubTypeLinkGroup_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [FK_AssetSubTypeLinkGroup_AssetType] FOREIGN KEY ([AssetTypeId]) REFERENCES [dbo].[AssetType]([Id]),
        CONSTRAINT [CK_AssetSubTypeLinkGroup_ReportName] CHECK (LEN(LTRIM(RTRIM([ReportName]))) > 0)
    );
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubTypeLinkGroup') AND [name] = N'UX_AssetSubTypeLinkGroup_Id_Type_Org')
BEGIN
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AssetSubTypeLinkGroup_Id_Type_Org] ON [dbo].[AssetSubTypeLinkGroup] ([Id], [AssetTypeId], [OrganizationId]);');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubTypeLinkGroup') AND [name] = N'UX_AssetSubTypeLinkGroup_Org_ReportName')
BEGIN
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AssetSubTypeLinkGroup_Org_ReportName] ON [dbo].[AssetSubTypeLinkGroup] ([OrganizationId], [ReportName]) WHERE [IsActive] = 1;');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubTypeLinkGroup') AND [name] = N'IX_AssetSubTypeLinkGroup_Org_Type')
BEGIN
    EXEC (N'CREATE NONCLUSTERED INDEX [IX_AssetSubTypeLinkGroup_Org_Type] ON [dbo].[AssetSubTypeLinkGroup] ([OrganizationId], [AssetTypeId]);');
END

IF OBJECT_ID(N'dbo.AssetSubTypeLinkMember', N'U') IS NULL
BEGIN
    -- Dynamic SQL: the composite FKs reference indexes created in this same batch.
    EXEC (N'CREATE TABLE [dbo].[AssetSubTypeLinkMember] (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AssetSubTypeLinkMember] PRIMARY KEY,
        [OrganizationId] INT NOT NULL,
        [GroupId] INT NOT NULL,
        [AssetTypeId] INT NOT NULL,
        [AssetSubTypeId] INT NOT NULL,
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_AssetSubTypeLinkMember_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_AssetSubTypeLinkMember_IsActive] DEFAULT (1),
        CONSTRAINT [FK_AssetSubTypeLinkMember_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [FK_AssetSubTypeLinkMember_Group] FOREIGN KEY ([GroupId], [AssetTypeId], [OrganizationId])
            REFERENCES [dbo].[AssetSubTypeLinkGroup]([Id], [AssetTypeId], [OrganizationId]),
        CONSTRAINT [FK_AssetSubTypeLinkMember_AssetSubType] FOREIGN KEY ([AssetSubTypeId], [AssetTypeId])
            REFERENCES [dbo].[AssetSubType]([Id], [AssetTypeId])
    );');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubTypeLinkMember') AND [name] = N'UX_AssetSubTypeLinkMember_SubType')
BEGIN
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AssetSubTypeLinkMember_SubType] ON [dbo].[AssetSubTypeLinkMember] ([AssetSubTypeId]);');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.AssetSubTypeLinkMember') AND [name] = N'IX_AssetSubTypeLinkMember_Group')
BEGIN
    EXEC (N'CREATE NONCLUSTERED INDEX [IX_AssetSubTypeLinkMember_Group] ON [dbo].[AssetSubTypeLinkMember] ([GroupId]) INCLUDE ([AssetSubTypeId], [OrganizationId]);');
END

DECLARE @now DATETIME = GETUTCDATE();
IF NOT EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Catalog.LinkItems')
BEGIN
    INSERT INTO [dbo].[Permission] ([Name],[Code],[Module],[Description],[CreatedAt],[IsActive])
    VALUES (N'Manage Linked Items', N'Catalog.LinkItems', N'Assets',
            N'Create, edit and delete linked items (sub-types of one asset type that reports count together)', @now, 1);
END

DECLARE @perm INT = (SELECT TOP 1 [Id] FROM [dbo].[Permission] WHERE [Code] = N'Catalog.LinkItems' ORDER BY [Id]);

INSERT INTO [dbo].[RolePermission] ([RoleId], [PermissionId], [OrganizationId])
SELECT r.[Id], @perm, r.[OrganizationId]
FROM [dbo].[Roles] r
WHERE r.[IsSystemRole] = 1
  AND r.[Name] = N'Company Admin'
  AND NOT EXISTS (SELECT 1 FROM [dbo].[RolePermission] rp WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = @perm);

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'114_AssetSubTypeLink.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'114_AssetSubTypeLink.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;
PRINT N'114 done: AssetSubTypeLinkGroup / AssetSubTypeLinkMember present; Catalog.LinkItems granted to Company Admin.';
GO
SET NOEXEC OFF;
GO
