using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <summary>
    /// Applies wiki schema changes that were previously added as hand-written migrations without a Designer
    /// (never executed by <c>Database.MigrateAsync</c>). Idempotent so partial production repairs remain safe.
    /// </summary>
    public partial class WikiOrphanSchemaSync : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[AiPrompts]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [content].[AiPrompts] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [Name] nvarchar(100) NOT NULL,
                        [Description] nvarchar(500) NULL,
                        [Icon] nvarchar(100) NULL,
                        [Category] nvarchar(100) NULL,
                        [SystemPrompt] nvarchar(max) NULL,
                        [UserPromptTemplate] nvarchar(max) NOT NULL,
                        [InputScope] varchar(20) NOT NULL,
                        [OutputType] varchar(30) NOT NULL,
                        [AiModel] nvarchar(200) NULL,
                        [Temperature] float NULL,
                        [MaxOutputTokens] int NULL,
                        [IsEnabled] bit NOT NULL CONSTRAINT [DF_AiPrompts_IsEnabled] DEFAULT 1,
                        [SortOrder] int NOT NULL CONSTRAINT [DF_AiPrompts_SortOrder] DEFAULT 0,
                        [AccessLevel] varchar(20) NOT NULL CONSTRAINT [DF_AiPrompts_AccessLevel] DEFAULT 'Editors',
                        [AllowOnSelection] bit NOT NULL CONSTRAINT [DF_AiPrompts_AllowOnSelection] DEFAULT 1,
                        [AllowOnPage] bit NOT NULL CONSTRAINT [DF_AiPrompts_AllowOnPage] DEFAULT 1,
                        [RequiresApplyConfirmation] bit NOT NULL CONSTRAINT [DF_AiPrompts_RequiresApplyConfirmation] DEFAULT 1,
                        [CreatedBy] uniqueidentifier NOT NULL,
                        [CreatedAt] datetimeoffset NOT NULL,
                        [UpdatedBy] uniqueidentifier NOT NULL,
                        [UpdatedAt] datetimeoffset NOT NULL,
                        [Revision] int NOT NULL CONSTRAINT [DF_AiPrompts_Revision] DEFAULT 1,
                        CONSTRAINT [PK_AiPrompts] PRIMARY KEY NONCLUSTERED ([Id]),
                        CONSTRAINT [AK_AiPrompts_TenantId_Id] UNIQUE CLUSTERED ([TenantId], [Id])
                    );
                    CREATE INDEX [IX_AiPrompts_TenantId_IsEnabled_SortOrder] ON [content].[AiPrompts] ([TenantId], [IsEnabled], [SortOrder]);
                    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_AiPrompts_SystemTenants')
                        ALTER TABLE [content].[AiPrompts] ADD CONSTRAINT [FK_AiPrompts_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("content", "AiPrompts");

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[AiPromptExecutions]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [content].[AiPromptExecutions] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [PromptId] uniqueidentifier NOT NULL,
                        [UserId] uniqueidentifier NOT NULL,
                        [InputScope] varchar(20) NOT NULL,
                        [PageId] uniqueidentifier NULL,
                        [InputLength] int NOT NULL,
                        [OutputLength] int NOT NULL,
                        [PromptTokens] int NOT NULL,
                        [CompletionTokens] int NOT NULL,
                        [ExecutedAt] datetimeoffset NOT NULL,
                        CONSTRAINT [PK_AiPromptExecutions] PRIMARY KEY NONCLUSTERED ([Id]),
                        CONSTRAINT [AK_AiPromptExecutions_TenantId_Id] UNIQUE CLUSTERED ([TenantId], [Id]),
                        CONSTRAINT [FK_AiPromptExecutions_Tenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]) ON DELETE CASCADE,
                        CONSTRAINT [FK_AiPromptExecutions_AiPrompts] FOREIGN KEY ([PromptId]) REFERENCES [content].[AiPrompts] ([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_AiPromptExecutions_TenantId_ExecutedAt] ON [content].[AiPromptExecutions] ([TenantId], [ExecutedAt]);
                    CREATE INDEX [IX_AiPromptExecutions_PromptId_ExecutedAt] ON [content].[AiPromptExecutions] ([PromptId], [ExecutedAt]);
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("content", "AiPromptExecutions");

            migrationBuilder.Sql("""
                IF NOT EXISTS (
                    SELECT 1 FROM sys.columns c
                    INNER JOIN sys.tables t ON c.object_id = t.object_id
                    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                    WHERE s.name = N'content' AND t.name = N'Templates' AND c.name = N'VariablesJson')
                    ALTER TABLE [content].[Templates] ADD [VariablesJson] nvarchar(max) NULL;
                """);

            migrationBuilder.Sql("""
                IF NOT EXISTS (
                    SELECT 1 FROM sys.columns c
                    INNER JOIN sys.tables t ON c.object_id = t.object_id
                    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                    WHERE s.name = N'content' AND t.name = N'CalendarEvents' AND c.name = N'SourceUid')
                    ALTER TABLE [content].[CalendarEvents] ADD [SourceUid] varchar(500) NULL;
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('content.CalendarEvents', 'SourceUid') IS NOT NULL
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_CalendarEvents_TenantId_CalendarId_SourceUid'
                         AND object_id = OBJECT_ID(N'[content].[CalendarEvents]'))
                    EXEC(N'CREATE INDEX [IX_CalendarEvents_TenantId_CalendarId_SourceUid] ON [content].[CalendarEvents] ([TenantId], [CalendarId], [SourceUid]) WHERE [SourceUid] IS NOT NULL;');
                """);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[IcsSubscriptions]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [content].[IcsSubscriptions] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [CalendarId] uniqueidentifier NOT NULL,
                        [Url] nvarchar(2000) NOT NULL,
                        [Label] nvarchar(200) NULL,
                        [LastFetchedAt] datetimeoffset NULL,
                        [NextFetchAt] datetimeoffset NULL,
                        [ErrorCount] int NOT NULL,
                        [LastError] nvarchar(500) NULL,
                        [CreatedAt] datetimeoffset NOT NULL,
                        CONSTRAINT [PK_IcsSubscriptions] PRIMARY KEY NONCLUSTERED ([Id]),
                        CONSTRAINT [AK_IcsSubscriptions_TenantId_Id] UNIQUE CLUSTERED ([TenantId], [Id])
                    );
                    CREATE INDEX [IX_IcsSubscriptions_TenantId_CalendarId] ON [content].[IcsSubscriptions] ([TenantId], [CalendarId]);
                    CREATE INDEX [IX_IcsSubscriptions_NextFetchAt] ON [content].[IcsSubscriptions] ([NextFetchAt]);
                    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_IcsSubscriptions_SystemTenants')
                        ALTER TABLE [content].[IcsSubscriptions] ADD CONSTRAINT [FK_IcsSubscriptions_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("content", "IcsSubscriptions");

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[PersonalCalendarLinks]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [content].[PersonalCalendarLinks] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [UserId] uniqueidentifier NOT NULL,
                        [Provider] varchar(16) NOT NULL,
                        [CalendarEmail] nvarchar(500) NOT NULL,
                        [ProtectedAccessToken] nvarchar(4000) NOT NULL,
                        [ProtectedRefreshToken] nvarchar(4000) NOT NULL,
                        [ExpiresAt] datetimeoffset NOT NULL,
                        [ConnectedAt] datetimeoffset NOT NULL,
                        [UpdatedAt] datetimeoffset NOT NULL,
                        CONSTRAINT [PK_PersonalCalendarLinks] PRIMARY KEY NONCLUSTERED ([Id]),
                        CONSTRAINT [AK_PersonalCalendarLinks_TenantId_Id] UNIQUE CLUSTERED ([TenantId], [Id])
                    );
                    CREATE UNIQUE INDEX [IX_PersonalCalendarLinks_TenantId_UserId_Provider] ON [content].[PersonalCalendarLinks] ([TenantId], [UserId], [Provider]);
                    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_PersonalCalendarLinks_SystemTenants')
                        ALTER TABLE [content].[PersonalCalendarLinks] ADD CONSTRAINT [FK_PersonalCalendarLinks_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("content", "PersonalCalendarLinks");

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[PageViewBuckets]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [content].[PageViewBuckets] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [ContentId] uniqueidentifier NOT NULL,
                        [BucketHour] datetimeoffset NOT NULL,
                        [Views] int NOT NULL CONSTRAINT [DF_PageViewBuckets_Views] DEFAULT 0,
                        CONSTRAINT [PK_PageViewBuckets] PRIMARY KEY ([Id])
                    );
                    CREATE UNIQUE INDEX [IX_PageViewBuckets_TenantId_ContentId_BucketHour] ON [content].[PageViewBuckets] ([TenantId], [ContentId], [BucketHour]);
                    CREATE INDEX [IX_PageViewBuckets_TenantId_BucketHour] ON [content].[PageViewBuckets] ([TenantId], [BucketHour]);
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("content", "PageViewBuckets");

            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[Notifications]') AND name = N'ContentId' AND is_nullable = 0)
                BEGIN
                    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Notifications_Content_TenantId_ContentId')
                        ALTER TABLE [content].[Notifications] DROP CONSTRAINT [FK_Notifications_Content_TenantId_ContentId];
                    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_TenantId_ContentId' AND object_id = OBJECT_ID(N'[content].[Notifications]'))
                        DROP INDEX [IX_Notifications_TenantId_ContentId] ON [content].[Notifications];
                    ALTER TABLE [content].[Notifications] ALTER COLUMN [ContentId] uniqueidentifier NULL;
                    CREATE INDEX [IX_Notifications_TenantId_ContentId] ON [content].[Notifications] ([TenantId], [ContentId]) WHERE [ContentId] IS NOT NULL;
                END
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);
        }
    }
}