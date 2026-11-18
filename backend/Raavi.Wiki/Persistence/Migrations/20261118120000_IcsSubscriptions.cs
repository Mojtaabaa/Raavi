using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IcsSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SourceUid",
                schema: "content",
                table: "CalendarEvents",
                type: "varchar(500)",
                maxLength: 500,
                unicode: false,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CalendarEvents_TenantId_CalendarId_SourceUid",
                schema: "content",
                table: "CalendarEvents",
                columns: new[] { "TenantId", "CalendarId", "SourceUid" },
                filter: "[SourceUid] IS NOT NULL");

            migrationBuilder.CreateTable(
                name: "IcsSubscriptions",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastFetchedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NextFetchAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ErrorCount = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IcsSubscriptions", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_IcsSubscriptions_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IcsSubscriptions_TenantId_CalendarId",
                schema: "content",
                table: "IcsSubscriptions",
                columns: new[] { "TenantId", "CalendarId" });

            migrationBuilder.CreateIndex(
                name: "IX_IcsSubscriptions_NextFetchAt",
                schema: "content",
                table: "IcsSubscriptions",
                column: "NextFetchAt");

            migrationBuilder.Sql("ALTER TABLE [content].[IcsSubscriptions] ADD CONSTRAINT [FK_IcsSubscriptions_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [content].[IcsSubscriptions] ENABLE ROW LEVEL SECURITY;");
            migrationBuilder.Sql("CREATE SECURITY POLICY [content].[IcsSubscriptions_RLS] ADD FILTER PREDICATE [dbo].[fn_TenantFilter]([TenantId]) ON [content].[IcsSubscriptions] WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CalendarEvents_TenantId_CalendarId_SourceUid",
                schema: "content",
                table: "CalendarEvents");

            migrationBuilder.DropColumn(
                name: "SourceUid",
                schema: "content",
                table: "CalendarEvents");

            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS [content].[IcsSubscriptions_RLS];");
            migrationBuilder.Sql("ALTER TABLE [content].[IcsSubscriptions] DROP CONSTRAINT IF EXISTS [FK_IcsSubscriptions_SystemTenants];");
            migrationBuilder.DropTable(name: "IcsSubscriptions", schema: "content");
        }
    }
}
