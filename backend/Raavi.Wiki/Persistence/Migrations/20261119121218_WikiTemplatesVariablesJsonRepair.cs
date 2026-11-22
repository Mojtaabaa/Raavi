using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <summary>
    /// Repairs production DBs where <c>20261119092002_WikiOrphanSchemaSync</c> is in <c>content.__EFMigrationsHistory</c>
    /// but <c>content.Templates.VariablesJson</c> was never added (manual history insert or partial apply).
    /// </summary>
    public partial class WikiTemplatesVariablesJsonRepair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[content].[Templates]', N'U') IS NOT NULL
                   AND NOT EXISTS (
                       SELECT 1 FROM sys.columns c
                       INNER JOIN sys.tables t ON c.object_id = t.object_id
                       INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                       WHERE s.name = N'content' AND t.name = N'Templates' AND c.name = N'VariablesJson')
                    ALTER TABLE [content].[Templates] ADD [VariablesJson] nvarchar(max) NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);
        }
    }
}
