using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicDocumentationPortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PagePublicSettings",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    AllowSearchIndexing = table.Column<bool>(type: "bit", nullable: false),
                    MetaDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PublicPublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublicPublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublicUnpublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagePublicSettings", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_PagePublicSettings_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_PagePublicSettings_Content_TenantId_Id",
                        columns: x => new { x.TenantId, x.Id },
                        principalSchema: "content",
                        principalTable: "Content",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SpacePublicPortals",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    PortalTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PortalDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DefaultLocale = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false, collation: "Latin1_General_100_BIN2"),
                    HomePageContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ShowSearch = table.Column<bool>(type: "bit", nullable: false),
                    ShowToc = table.Column<bool>(type: "bit", nullable: false),
                    ShowBreadcrumbs = table.Column<bool>(type: "bit", nullable: false),
                    ShowLastUpdated = table.Column<bool>(type: "bit", nullable: false),
                    ShowContributors = table.Column<bool>(type: "bit", nullable: false),
                    FooterMarkdown = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PortalRevision = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpacePublicPortals", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_SpacePublicPortals_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_SpacePublicPortals_Spaces_TenantId_Id",
                        columns: x => new { x.TenantId, x.Id },
                        principalSchema: "spaces",
                        principalTable: "Spaces",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PagePublicSettings_TenantId_SpaceId_IsPublic",
                schema: "content",
                table: "PagePublicSettings",
                columns: new[] { "TenantId", "SpaceId", "IsPublic" });

            migrationBuilder.CreateIndex(
                name: "IX_SpacePublicPortals_TenantId_Enabled",
                schema: "content",
                table: "SpacePublicPortals",
                columns: new[] { "TenantId", "Enabled" });

            migrationBuilder.Sql("ALTER TABLE [content].[PagePublicSettings] ADD CONSTRAINT [FK_PagePublicSettings_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [content].[SpacePublicPortals] ADD CONSTRAINT [FK_SpacePublicPortals_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("content", "PagePublicSettings");
            migrationBuilder.AddTenantIsolation("content", "SpacePublicPortals");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "SpacePublicPortals");
            migrationBuilder.DropTenantIsolation("content", "PagePublicSettings");
            migrationBuilder.DropTable(
                name: "PagePublicSettings",
                schema: "content");

            migrationBuilder.DropTable(
                name: "SpacePublicPortals",
                schema: "content");
        }
    }
}
