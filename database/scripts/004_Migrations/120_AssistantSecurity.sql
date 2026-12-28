-- 120: Assistant security tables (tenant settings, conversations, pending actions, append-only audit).
-- Additive and idempotent. Re-run safe.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'[dbo].[TenantAssistantSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TenantAssistantSettings] (
        [OrganizationId] INT NOT NULL,
        [Mode] NVARCHAR(16) NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Mode] DEFAULT (N'Off'),
        [AllowedRoleIdsJson] NVARCHAR(1000) NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Roles] DEFAULT (N'[]'),
        [ModelTier] NVARCHAR(32) NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Tier] DEFAULT (N'FastOnly'),
        [MaxTurnsPerHour] INT NOT NULL CONSTRAINT [DF_TenantAssistantSettings_TurnsHour] DEFAULT (30),
        [MaxWritesPerDay] INT NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Writes] DEFAULT (10),
        [MaxTurnsPerDay] INT NOT NULL CONSTRAINT [DF_TenantAssistantSettings_TurnsDay] DEFAULT (200),
        [ConversationRetentionDays] INT NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Retain] DEFAULT (30),
        [PendingActionMinutes] INT NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Pending] DEFAULT (10),
        [UpdatedAtUtc] DATETIME2(3) NOT NULL CONSTRAINT [DF_TenantAssistantSettings_Updated] DEFAULT (SYSUTCDATETIME()),
        [UpdatedByUserId] NVARCHAR(128) NULL,
        CONSTRAINT [PK_TenantAssistantSettings] PRIMARY KEY CLUSTERED ([OrganizationId]),
        CONSTRAINT [FK_TenantAssistantSettings_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [CK_TenantAssistantSettings_Mode] CHECK ([Mode] IN (N'Off', N'ReadOnly', N'Write')),
        CONSTRAINT [CK_TenantAssistantSettings_Tier] CHECK ([ModelTier] IN (N'FastOnly', N'FastAndAgent')),
        CONSTRAINT [CK_TenantAssistantSettings_TurnsHour] CHECK ([MaxTurnsPerHour] BETWEEN 1 AND 500),
        CONSTRAINT [CK_TenantAssistantSettings_Writes] CHECK ([MaxWritesPerDay] BETWEEN 0 AND 200),
        CONSTRAINT [CK_TenantAssistantSettings_TurnsDay] CHECK ([MaxTurnsPerDay] BETWEEN 1 AND 5000),
        CONSTRAINT [CK_TenantAssistantSettings_Retain] CHECK ([ConversationRetentionDays] BETWEEN 1 AND 365),
        CONSTRAINT [CK_TenantAssistantSettings_Pending] CHECK ([PendingActionMinutes] BETWEEN 2 AND 30)
    );
END

IF OBJECT_ID(N'[dbo].[AssistantConversation]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AssistantConversation] (
        [Id] UNIQUEIDENTIFIER NOT NULL,
        [OrganizationId] INT NOT NULL,
        [UserId] NVARCHAR(128) NOT NULL,
        [Title] NVARCHAR(200) NULL,
        [Status] NVARCHAR(16) NOT NULL CONSTRAINT [DF_AssistantConversation_Status] DEFAULT (N'Open'),
        [CreatedAtUtc] DATETIME2(3) NOT NULL CONSTRAINT [DF_AssistantConversation_Created] DEFAULT (SYSUTCDATETIME()),
        [UpdatedAtUtc] DATETIME2(3) NOT NULL CONSTRAINT [DF_AssistantConversation_Updated] DEFAULT (SYSUTCDATETIME()),
        [ExpiresAtUtc] DATETIME2(3) NOT NULL,
        CONSTRAINT [PK_AssistantConversation] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [FK_AssistantConversation_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [FK_AssistantConversation_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users]([Id]),
        CONSTRAINT [CK_AssistantConversation_Status] CHECK ([Status] IN (N'Open', N'Closed'))
    );
    CREATE INDEX [IX_AssistantConversation_Org_User_Updated]
        ON [dbo].[AssistantConversation] ([OrganizationId], [UserId], [UpdatedAtUtc] DESC);
    CREATE INDEX [IX_AssistantConversation_Org_Expires]
        ON [dbo].[AssistantConversation] ([OrganizationId], [ExpiresAtUtc]);
END

IF OBJECT_ID(N'[dbo].[AssistantMessage]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AssistantMessage] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL,
        [OrganizationId] INT NOT NULL,
        [ConversationId] UNIQUEIDENTIFIER NOT NULL,
        [Role] NVARCHAR(16) NOT NULL,
        [Content] NVARCHAR(4000) NOT NULL,
        [ToolName] NVARCHAR(64) NULL,
        [CreatedAtUtc] DATETIME2(3) NOT NULL CONSTRAINT [DF_AssistantMessage_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_AssistantMessage] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [FK_AssistantMessage_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [FK_AssistantMessage_Conversation] FOREIGN KEY ([ConversationId]) REFERENCES [dbo].[AssistantConversation]([Id]),
        CONSTRAINT [CK_AssistantMessage_Role] CHECK ([Role] IN (N'User', N'Assistant', N'Tool', N'System'))
    );
    CREATE INDEX [IX_AssistantMessage_Org_Conversation_Id]
        ON [dbo].[AssistantMessage] ([OrganizationId], [ConversationId], [Id]);
END

IF OBJECT_ID(N'[dbo].[AssistantPendingAction]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AssistantPendingAction] (
        [Id] UNIQUEIDENTIFIER NOT NULL,
        [OrganizationId] INT NOT NULL,
        [UserId] NVARCHAR(128) NOT NULL,
        [ConversationId] UNIQUEIDENTIFIER NOT NULL,
        [ToolName] NVARCHAR(64) NOT NULL,
        [PayloadJson] NVARCHAR(MAX) NOT NULL,
        [PayloadSha256] CHAR(64) NOT NULL,
        [TokenHash] CHAR(64) NOT NULL,
        [Status] NVARCHAR(16) NOT NULL,
        [IdempotencyKey] NVARCHAR(64) NOT NULL,
        [ImpersonationStamp] NVARCHAR(64) NOT NULL,
        [ImpersonatedByUserId] NVARCHAR(128) NULL,
        [CreatedAtUtc] DATETIME2(3) NOT NULL CONSTRAINT [DF_AssistantPendingAction_Created] DEFAULT (SYSUTCDATETIME()),
        [ExpiresAtUtc] DATETIME2(3) NOT NULL,
        [ClaimedAtUtc] DATETIME2(3) NULL,
        [ExecutedAtUtc] DATETIME2(3) NULL,
        [ResultSummary] NVARCHAR(500) NULL,
        [AssistantAuditLogId] BIGINT NULL,
        CONSTRAINT [PK_AssistantPendingAction] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [UQ_AssistantPendingAction_Org_Idempotency] UNIQUE ([OrganizationId], [IdempotencyKey]),
        CONSTRAINT [FK_AssistantPendingAction_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [FK_AssistantPendingAction_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users]([Id]),
        CONSTRAINT [FK_AssistantPendingAction_Conversation] FOREIGN KEY ([ConversationId]) REFERENCES [dbo].[AssistantConversation]([Id]),
        CONSTRAINT [CK_AssistantPendingAction_Status] CHECK ([Status] IN (N'Pending', N'Executing', N'Executed', N'Failed', N'Cancelled', N'Expired', N'Rejected')),
        CONSTRAINT [CK_AssistantPendingAction_PayloadSha256] CHECK ([PayloadSha256] NOT LIKE '%[^0-9A-Fa-f]%'),
        CONSTRAINT [CK_AssistantPendingAction_TokenHash] CHECK ([TokenHash] NOT LIKE '%[^0-9A-Fa-f]%')
    );
    CREATE INDEX [IX_AssistantPendingAction_Org_User_Status]
        ON [dbo].[AssistantPendingAction] ([OrganizationId], [UserId], [Status], [ExpiresAtUtc]);
    CREATE INDEX [IX_AssistantPendingAction_Org_Conversation]
        ON [dbo].[AssistantPendingAction] ([OrganizationId], [ConversationId]);
END

IF COL_LENGTH(N'[dbo].[AssistantPendingAction]', N'PreviewJson') IS NULL
BEGIN
    ALTER TABLE [dbo].[AssistantPendingAction] ADD [PreviewJson] NVARCHAR(MAX) NULL;
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_AssistantPendingAction_TokenHash' AND object_id = OBJECT_ID(N'[dbo].[AssistantPendingAction]'))
BEGIN
    CREATE UNIQUE INDEX [UQ_AssistantPendingAction_TokenHash] ON [dbo].[AssistantPendingAction] ([TokenHash]);
END

IF OBJECT_ID(N'[dbo].[AssistantAuditLog]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AssistantAuditLog] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL,
        [OrganizationId] INT NOT NULL,
        [ActorUserId] NVARCHAR(128) NOT NULL,
        [ImpersonatedByUserId] NVARCHAR(128) NULL,
        [ImpersonationRequestId] INT NULL,
        [ConversationId] UNIQUEIDENTIFIER NULL,
        [PendingActionId] UNIQUEIDENTIFIER NULL,
        [AuditLogId] INT NULL,
        [CorrelationId] NVARCHAR(64) NOT NULL,
        [ToolName] NVARCHAR(64) NULL,
        [Decision] NVARCHAR(16) NOT NULL,
        [LatencyMs] INT NULL,
        [ModelName] NVARCHAR(128) NULL,
        [ArgumentSummary] NVARCHAR(500) NULL,
        [CreatedAtUtc] DATETIME2(3) NOT NULL CONSTRAINT [DF_AssistantAuditLog_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_AssistantAuditLog] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [FK_AssistantAuditLog_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization]([Id]),
        CONSTRAINT [CK_AssistantAuditLog_Decision] CHECK ([Decision] IN (N'Allowed', N'Blocked', N'Confirmed', N'Canceled', N'Failed'))
    );
    CREATE INDEX [IX_AssistantAuditLog_Org_Created]
        ON [dbo].[AssistantAuditLog] ([OrganizationId], [CreatedAtUtc] DESC);
    CREATE INDEX [IX_AssistantAuditLog_Org_Actor]
        ON [dbo].[AssistantAuditLog] ([OrganizationId], [ActorUserId], [CreatedAtUtc] DESC);
END

IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'120_AssistantSecurity.sql')
BEGIN
    INSERT INTO [dbo].[SchemaMigrationHistory] ([ScriptName], [Checksum], [AppliedAt], [AppliedBy])
    VALUES (N'120_AssistantSecurity.sql', NULL, SYSUTCDATETIME(), SUSER_SNAME());
END

COMMIT TRANSACTION;