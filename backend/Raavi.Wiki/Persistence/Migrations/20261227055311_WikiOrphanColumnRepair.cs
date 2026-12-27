using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WikiOrphanColumnRepair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[CalendarEvents]', N'U') IS NOT NULL
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'content' AND t.name = N'CalendarEvents' AND c.name = N'SourceUid')
                BEGIN
                    ALTER TABLE [content].[CalendarEvents] ADD [SourceUid] varchar(500) NULL;
                END

                IF OBJECT_ID(N'[content].[CalendarEvents]', N'U') IS NOT NULL
                   AND EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'content' AND t.name = N'CalendarEvents' AND c.name = N'SourceUid')
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_CalendarEvents_TenantId_CalendarId_SourceUid'
                         AND object_id = OBJECT_ID(N'[content].[CalendarEvents]'))
                BEGIN
                    EXEC(N'CREATE INDEX [IX_CalendarEvents_TenantId_CalendarId_SourceUid] ON [content].[CalendarEvents] ([TenantId], [CalendarId], [SourceUid]) WHERE [SourceUid] IS NOT NULL;');
                END
                """);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[Notifications]', N'U') IS NOT NULL
                   AND EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'content' AND t.name = N'Notifications' AND c.name = N'ContentId' AND c.is_nullable = 0)
                BEGIN
                    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Notifications_Content_TenantId_ContentId' AND parent_object_id = OBJECT_ID(N'[content].[Notifications]'))
                        ALTER TABLE [content].[Notifications] DROP CONSTRAINT [FK_Notifications_Content_TenantId_ContentId];
                    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_TenantId_ContentId' AND object_id = OBJECT_ID(N'[content].[Notifications]'))
                        DROP INDEX [IX_Notifications_TenantId_ContentId] ON [content].[Notifications];
                    ALTER TABLE [content].[Notifications] ALTER COLUMN [ContentId] uniqueidentifier NULL;
                END

                IF OBJECT_ID(N'[content].[Notifications]', N'U') IS NOT NULL
                   AND EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'content' AND t.name = N'Notifications' AND c.name = N'ContentId')
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_Notifications_TenantId_ContentId'
                         AND object_id = OBJECT_ID(N'[content].[Notifications]'))
                BEGIN
                    EXEC(N'CREATE INDEX [IX_Notifications_TenantId_ContentId] ON [content].[Notifications] ([TenantId], [ContentId]) WHERE [ContentId] IS NOT NULL;');
                END
                """);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[PagePublicSettings]', N'U') IS NOT NULL
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[PagePublicSettings]') AND name = N'CanonicalUrl')
                        ALTER TABLE [content].[PagePublicSettings] ADD [CanonicalUrl] nvarchar(500) NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[PagePublicSettings]') AND name = N'OgImageUrl')
                        ALTER TABLE [content].[PagePublicSettings] ADD [OgImageUrl] nvarchar(500) NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[PagePublicSettings]') AND name = N'RobotsNoArchive')
                        ALTER TABLE [content].[PagePublicSettings] ADD [RobotsNoArchive] bit NOT NULL CONSTRAINT [DF_PagePublicSettings_RobotsNoArchive] DEFAULT CAST(0 AS bit);
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[PagePublicSettings]') AND name = N'SeoTitle')
                        ALTER TABLE [content].[PagePublicSettings] ADD [SeoTitle] nvarchar(200) NULL;
                END

                IF OBJECT_ID(N'[content].[SpacePublicPortals]', N'U') IS NOT NULL
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[SpacePublicPortals]') AND name = N'DefaultOgImageUrl')
                        ALTER TABLE [content].[SpacePublicPortals] ADD [DefaultOgImageUrl] nvarchar(500) NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[content].[SpacePublicPortals]') AND name = N'SeoSiteName')
                        ALTER TABLE [content].[SpacePublicPortals] ADD [SeoSiteName] nvarchar(200) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[ContentPagePersonalHighlights]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [content].[ContentPagePersonalHighlights] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [UserId] uniqueidentifier NULL,
                        [GuestId] uniqueidentifier NULL,
                        [ContentId] uniqueidentifier NOT NULL,
                        [Json] nvarchar(max) NOT NULL,
                        [UpdatedAt] datetimeoffset NOT NULL,
                        CONSTRAINT [PK_ContentPagePersonalHighlights] PRIMARY KEY NONCLUSTERED ([Id]),
                        CONSTRAINT [AK_ContentPagePersonalHighlights_TenantId_Id] UNIQUE CLUSTERED ([TenantId], [Id]),
                        CONSTRAINT [CK_ContentPagePersonalHighlights_Owner] CHECK (([UserId] IS NOT NULL AND [GuestId] IS NULL) OR ([UserId] IS NULL AND [GuestId] IS NOT NULL)),
                        CONSTRAINT [FK_ContentPagePersonalHighlights_Content_TenantId_ContentId] FOREIGN KEY ([TenantId], [ContentId]) REFERENCES [content].[Content] ([TenantId], [Id]) ON DELETE CASCADE
                    );
                END

                IF OBJECT_ID(N'[content].[ContentPagePersonalHighlights]', N'U') IS NOT NULL
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentPagePersonalHighlights_TenantId_ContentId' AND object_id = OBJECT_ID(N'[content].[ContentPagePersonalHighlights]'))
                        CREATE INDEX [IX_ContentPagePersonalHighlights_TenantId_ContentId] ON [content].[ContentPagePersonalHighlights] ([TenantId], [ContentId]);
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentPagePersonalHighlights_TenantId_GuestId' AND object_id = OBJECT_ID(N'[content].[ContentPagePersonalHighlights]'))
                        CREATE INDEX [IX_ContentPagePersonalHighlights_TenantId_GuestId] ON [content].[ContentPagePersonalHighlights] ([TenantId], [GuestId]) WHERE [GuestId] IS NOT NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentPagePersonalHighlights_TenantId_GuestId_ContentId' AND object_id = OBJECT_ID(N'[content].[ContentPagePersonalHighlights]'))
                        CREATE UNIQUE INDEX [IX_ContentPagePersonalHighlights_TenantId_GuestId_ContentId] ON [content].[ContentPagePersonalHighlights] ([TenantId], [GuestId], [ContentId]) WHERE [GuestId] IS NOT NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentPagePersonalHighlights_TenantId_UserId' AND object_id = OBJECT_ID(N'[content].[ContentPagePersonalHighlights]'))
                        CREATE INDEX [IX_ContentPagePersonalHighlights_TenantId_UserId] ON [content].[ContentPagePersonalHighlights] ([TenantId], [UserId]) WHERE [UserId] IS NOT NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentPagePersonalHighlights_TenantId_UserId_ContentId' AND object_id = OBJECT_ID(N'[content].[ContentPagePersonalHighlights]'))
                        CREATE UNIQUE INDEX [IX_ContentPagePersonalHighlights_TenantId_UserId_ContentId] ON [content].[ContentPagePersonalHighlights] ([TenantId], [UserId], [ContentId]) WHERE [UserId] IS NOT NULL;
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("content", "ContentPagePersonalHighlights");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
