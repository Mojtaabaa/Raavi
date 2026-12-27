using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TemplateLibraryCategoryRevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "content",
                table: "Templates",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: false,
                defaultValue: "General",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateTable(
                name: "TemplateRevisions",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContentJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    VariablesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Category = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SavedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateRevisions", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TemplateRevisions_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TemplateRevisions_Templates_TenantId_TemplateId",
                        columns: x => new { x.TenantId, x.TemplateId },
                        principalSchema: "content",
                        principalTable: "Templates",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Templates_TenantId_SpaceId_Category",
                schema: "content",
                table: "Templates",
                columns: new[] { "TenantId", "SpaceId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_TemplateRevisions_TenantId_TemplateId_Revision",
                schema: "content",
                table: "TemplateRevisions",
                columns: new[] { "TenantId", "TemplateId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TemplateRevisions_TenantId_TemplateId_SavedAt",
                schema: "content",
                table: "TemplateRevisions",
                columns: new[] { "TenantId", "TemplateId", "SavedAt" });

            migrationBuilder.AddTenantIsolation("content", "TemplateRevisions");

            migrationBuilder.Sql("""
                UPDATE content.Templates SET Category = 'Decision' WHERE Description LIKE '[raavi:system=decision-record]%';
                UPDATE content.Templates SET Category = 'Incident' WHERE Description LIKE '[raavi:system=incident-record]%';
                UPDATE content.Templates SET Category = 'System' WHERE Description LIKE '[raavi:system=system-catalog]%';
                UPDATE content.Templates SET Category = 'Meeting' WHERE Description LIKE '[raavi:system=meeting-minutes]%';
                UPDATE content.Templates SET Category = 'General' WHERE Category = '' OR Category IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "TemplateRevisions");

            migrationBuilder.DropTable(
                name: "TemplateRevisions",
                schema: "content");

            migrationBuilder.DropIndex(
                name: "IX_Templates_TenantId_SpaceId_Category",
                schema: "content",
                table: "Templates");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "content",
                table: "Templates");
        }
    }
}
