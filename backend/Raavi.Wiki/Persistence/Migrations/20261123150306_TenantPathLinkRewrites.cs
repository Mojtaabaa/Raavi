using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantPathLinkRewrites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantPathLinkRewrites",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Prefix = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    BaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPathLinkRewrites", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TenantPathLinkRewrites_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantPathLinkRewrites_TenantId_Prefix",
                schema: "content",
                table: "TenantPathLinkRewrites",
                columns: new[] { "TenantId", "Prefix" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPathLinkRewrites_TenantId_SortOrder",
                schema: "content",
                table: "TenantPathLinkRewrites",
                columns: new[] { "TenantId", "SortOrder" });

            migrationBuilder.DropIndex(
                name: "IX_BlogMeta_ContentId",
                schema: "content",
                table: "BlogMeta");

            migrationBuilder.CreateIndex(
                name: "IX_BlogMeta_TenantId_ContentId",
                schema: "content",
                table: "BlogMeta",
                columns: new[] { "TenantId", "ContentId" },
                unique: true);

            migrationBuilder.Sql("ALTER TABLE [content].[TenantPathLinkRewrites] ADD CONSTRAINT [FK_TenantPathLinkRewrites_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("content", "TenantPathLinkRewrites");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "TenantPathLinkRewrites");

            migrationBuilder.DropIndex(
                name: "IX_BlogMeta_TenantId_ContentId",
                schema: "content",
                table: "BlogMeta");

            migrationBuilder.CreateIndex(
                name: "IX_BlogMeta_ContentId",
                schema: "content",
                table: "BlogMeta",
                column: "ContentId",
                unique: true);

            migrationBuilder.DropTable(
                name: "TenantPathLinkRewrites",
                schema: "content");
        }
    }
}
