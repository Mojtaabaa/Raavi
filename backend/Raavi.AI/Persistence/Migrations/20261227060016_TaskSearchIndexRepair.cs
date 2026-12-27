using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.AI.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskSearchIndexRepair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[ai].[Chunks]', N'U') IS NOT NULL
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'ai' AND t.name = N'Chunks' AND c.name = N'TaskId')
                BEGIN
                    ALTER TABLE [ai].[Chunks] ADD [TaskId] uniqueidentifier NULL;
                END

                IF OBJECT_ID(N'[ai].[Chunks]', N'U') IS NOT NULL
                   AND EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'ai' AND t.name = N'Chunks' AND c.name = N'TaskId')
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_Chunks_TenantId_TaskId_Position'
                         AND object_id = OBJECT_ID(N'[ai].[Chunks]'))
                BEGIN
                    EXEC(N'CREATE UNIQUE INDEX [IX_Chunks_TenantId_TaskId_Position] ON [ai].[Chunks] ([TenantId], [TaskId], [Position]) WHERE [TaskId] IS NOT NULL;');
                END

                IF OBJECT_ID(N'[ai].[IndexedTasks]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [ai].[IndexedTasks] (
                        [Id] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [TaskId] uniqueidentifier NOT NULL,
                        [Revision] int NOT NULL,
                        [EmbeddingModel] nvarchar(100) NOT NULL,
                        [IndexedAt] datetimeoffset NOT NULL,
                        CONSTRAINT [PK_IndexedTasks] PRIMARY KEY NONCLUSTERED ([Id]),
                        CONSTRAINT [AK_IndexedTasks_TenantId_Id] UNIQUE CLUSTERED ([TenantId], [Id])
                    );
                END

                IF OBJECT_ID(N'[ai].[IndexedTasks]', N'U') IS NOT NULL
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_IndexedTasks_TenantId_TaskId'
                         AND object_id = OBJECT_ID(N'[ai].[IndexedTasks]'))
                BEGIN
                    EXEC(N'CREATE UNIQUE INDEX [IX_IndexedTasks_TenantId_TaskId] ON [ai].[IndexedTasks] ([TenantId], [TaskId]);');
                END
                """);

            migrationBuilder.AddTenantIsolationIfMissing("ai", "IndexedTasks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
