-- 02  Migration 115_LabelPrintReportAndApprovalReminders.  LIVE_RUN_BY_ALLAN.
-- Source: database/scripts/004_Migrations/115_LabelPrintReportAndApprovalReminders.sql (same statements), plus the guard below.
-- Guard: right database AND a COPY_ONLY full backup of THIS database (script 00) finished in the last 2 hours
-- (msdb.dbo.backupset, taken after the database was created/restored). Otherwise nothing runs.
-- Run in SSMS or sqlcmd only, NOT the web Sys/Database console: the guard relies on GO batches and SET NOEXEC.
-- Expected result: 'Commands completed successfully.'  If it fails: the transaction rolls back by itself; STOP and see README.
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
-- 115: printed-label admin report permission + approval-reminder sent-log.
-- Additive and idempotent: no existing table, column, index or row is changed except
-- inserting Permission Reports.LabelPrints (if missing) and granting it to every system
-- "Company Admin" role (if missing). Company Admin already bypasses tenant permissions;
-- the grant keeps the Roles matrix truthful and lets other roles be given the right later.
-- 112 is held (section-heads), 113 is in the GA4 worktree, 114 is linked items: 115 is next.
-- Reminder interval N (default 5) is a SystemSetting (Notification.ApprovalReminderDays), not a column.
-- Rollback (only after redeploying a build without this feature):
--   DROP TABLE [dbo].[ApprovalReminderSentLog];
--   DELETE rp FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId] WHERE p.[Code] = N'Reports.LabelPrints';
--   DELETE FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints';
--   DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql';
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @now DATETIME = GETUTCDATE();
IF NOT EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints')
BEGIN
    INSERT INTO [dbo].[Permission] ([Name],[Code],[Module],[Description],[CreatedAt],[IsActive])
    VALUES (N'View printed label counts', N'Reports.LabelPrints', N'Reports',
            N'View company-wide printed-label totals and breakdowns (first prints and reprints). Company Admin by default; can be granted on Roles.',
            @now, 1);
END

DECLARE @perm INT = (SELECT TOP 1 [Id] FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints' ORDER BY [Id]);

INSERT INTO [dbo].[RolePermission] ([RoleId], [PermissionId], [OrganizationId])
SELECT r.[Id], @perm, r.[OrganizationId]
FROM [dbo].[Roles] r
WHERE r.[IsSystemRole] = 1
  AND r.[Name] = N'Company Admin'
  AND NOT EXISTS (SELECT 1 FROM [dbo].[RolePermission] rp WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = @perm);

IF OBJECT_ID(N'dbo.ApprovalReminderSentLog', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ApprovalReminderSentLog]
    (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ApprovalReminderSentLog] PRIMARY KEY CLUSTERED,
        [OrganizationId] INT NOT NULL CONSTRAINT [FK_ApprovalReminderSentLog_Organization] FOREIGN KEY REFERENCES [dbo].[Organization]([Id]),
        [ItemType] NVARCHAR(40) NOT NULL,
        [ItemId] INT NOT NULL,
        [StageNumber] INT NOT NULL CONSTRAINT [DF_ApprovalReminderSentLog_StageNumber] DEFAULT (1),
        [RecipientUserId] NVARCHAR(256) NOT NULL,
        [PeriodIndex] INT NOT NULL,
        [ReminderDays] INT NOT NULL,
        [SentAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_ApprovalReminderSentLog_SentAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [CK_ApprovalReminderSentLog_ItemType] CHECK ([ItemType] IN (N'Requisition', N'AssetRequest')),
        CONSTRAINT [CK_ApprovalReminderSentLog_PeriodIndex] CHECK ([PeriodIndex] >= 1),
        CONSTRAINT [CK_ApprovalReminderSentLog_ReminderDays] CHECK ([ReminderDays] >= 1),
        CONSTRAINT [CK_ApprovalReminderSentLog_StageNumber] CHECK ([StageNumber] >= 1)
    );
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ApprovalReminderSentLog_Period]
        ON [dbo].[ApprovalReminderSentLog] ([OrganizationId], [ItemType], [ItemId], [StageNumber], [RecipientUserId], [PeriodIndex]);
    CREATE NONCLUSTERED INDEX [IX_ApprovalReminderSentLog_Org_SentAt]
        ON [dbo].[ApprovalReminderSentLog] ([OrganizationId], [SentAt]);
END

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'115_LabelPrintReportAndApprovalReminders.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM [dbo].[Permission] WHERE [Code] = N'Reports.LabelPrints') AS PermissionRows,
    (SELECT COUNT(*) FROM [dbo].[Roles] WHERE [IsSystemRole] = 1 AND [Name] = N'Company Admin') AS CompanyAdminRoles,
    (SELECT COUNT(*) FROM [dbo].[RolePermission] rp JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
        JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
     WHERE p.[Code] = N'Reports.LabelPrints' AND r.[IsSystemRole] = 1 AND r.[Name] = N'Company Admin') AS CompanyAdminGrants,
    CASE WHEN OBJECT_ID(N'dbo.ApprovalReminderSentLog', N'U') IS NULL THEN 0 ELSE 1 END AS SentLogTablePresent,
    (SELECT COUNT(*) FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'115_LabelPrintReportAndApprovalReminders.sql') AS HistoryRows;
GO
SET NOEXEC OFF;
GO