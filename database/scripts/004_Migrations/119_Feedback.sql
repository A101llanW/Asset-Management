-- 119: Help and Feedback chat. Tables Feedback and FeedbackMessage.
-- Additive and idempotent. Alert address is platform setting FeedbackAlertEmail (not seeded here).
-- Rollback: 119_Rollback_Feedback_PREPARE_DO_NOT_RUN.sql (do not run without approval).
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Feedback', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Feedback]
    (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_Feedback] PRIMARY KEY CLUSTERED,
        [OrganizationId] INT NOT NULL,
        [CreatedById] NVARCHAR(128) NOT NULL,
        [CreatedByName] NVARCHAR(200) NULL,
        [CreatedByEmail] NVARCHAR(256) NULL,
        [FeedbackType] NVARCHAR(20) NOT NULL,
        [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_Feedback_Status] DEFAULT (N'New'),
        [Subject] NVARCHAR(200) NULL,
        [PageUrl] NVARCHAR(500) NULL,
        [UserAgent] NVARCHAR(400) NULL,
        [CreatedAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_Feedback_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        [LastMessageAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_Feedback_LastMessageAt] DEFAULT (SYSUTCDATETIME()),
        [UserLastReadAt] DATETIME2(3) NULL,
        [AdminLastReadAt] DATETIME2(3) NULL,
        [StatusChangedAt] DATETIME2(3) NULL,
        [StatusChangedById] NVARCHAR(128) NULL
    );
    CREATE NONCLUSTERED INDEX [IX_Feedback_Org_User] ON [dbo].[Feedback] ([OrganizationId], [CreatedById], [LastMessageAt] DESC);
    CREATE NONCLUSTERED INDEX [IX_Feedback_Status] ON [dbo].[Feedback] ([Status], [LastMessageAt] DESC);
END

IF OBJECT_ID(N'dbo.FeedbackMessage', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[FeedbackMessage]
    (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_FeedbackMessage] PRIMARY KEY CLUSTERED,
        [FeedbackId] INT NOT NULL CONSTRAINT [FK_FeedbackMessage_Feedback] REFERENCES [dbo].[Feedback]([Id]),
        [OrganizationId] INT NOT NULL,
        [AuthorId] NVARCHAR(128) NULL,
        [AuthorName] NVARCHAR(200) NULL,
        [IsFromAdmin] BIT NOT NULL CONSTRAINT [DF_FeedbackMessage_IsFromAdmin] DEFAULT (0),
        [Body] NVARCHAR(MAX) NOT NULL,
        [PageUrl] NVARCHAR(500) NULL,
        [UserAgent] NVARCHAR(400) NULL,
        [ScreenshotOriginalName] NVARCHAR(200) NULL,
        [ScreenshotStoredName] NVARCHAR(80) NULL,
        [ScreenshotContentType] NVARCHAR(80) NULL,
        [ScreenshotSizeBytes] INT NULL,
        [CreatedAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_FeedbackMessage_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        [EmailAlertStatus] NVARCHAR(20) NULL,
        [EmailAlertError] NVARCHAR(400) NULL,
        [EmailAlertAt] DATETIME2(3) NULL
    );
    CREATE NONCLUSTERED INDEX [IX_FeedbackMessage_Feedback] ON [dbo].[FeedbackMessage] ([FeedbackId], [Id]);
    CREATE NONCLUSTERED INDEX [IX_FeedbackMessage_Org] ON [dbo].[FeedbackMessage] ([OrganizationId], [Id]);
END

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'119_Feedback.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'119_Feedback.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM sys.tables WHERE name = N'Feedback') AS FeedbackTable,
    (SELECT COUNT(*) FROM sys.tables WHERE name = N'FeedbackMessage') AS FeedbackMessageTable,
    (SELECT COUNT(*) FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'119_Feedback.sql') AS HistoryRows;
GO
