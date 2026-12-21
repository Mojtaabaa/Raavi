using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public class ContentPagePersonalHighlights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContentPagePersonalHighlights",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GuestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentPagePersonalHighlights", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_ContentPagePersonalHighlights_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.CheckConstraint("CK_ContentPagePersonalHighlights_Owner", "([UserId] IS NOT NULL AND [GuestId] IS NULL) OR ([UserId] IS NULL AND [GuestId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ContentPagePersonalHighlights_Content_TenantId_ContentId",
                        columns: x => new { x.TenantId, x.ContentId },
                        principalSchema: "content",
                        principalTable: "Content",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContentPagePersonalHighlights_TenantId_ContentId",
                schema: "content",
                table: "ContentPagePersonalHighlights",
                columns: new[] { "TenantId", "ContentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ContentPagePersonalHighlights_TenantId_GuestId",
                schema: "content",
                table: "ContentPagePersonalHighlights",
                columns: new[] { "TenantId", "GuestId" },
                filter: "[GuestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContentPagePersonalHighlights_TenantId_GuestId_ContentId",
                schema: "content",
                table: "ContentPagePersonalHighlights",
                columns: new[] { "TenantId", "GuestId", "ContentId" },
                unique: true,
                filter: "[GuestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContentPagePersonalHighlights_TenantId_UserId",
                schema: "content",
                table: "ContentPagePersonalHighlights",
                columns: new[] { "TenantId", "UserId" },
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContentPagePersonalHighlights_TenantId_UserId_ContentId",
                schema: "content",
                table: "ContentPagePersonalHighlights",
                columns: new[] { "TenantId", "UserId", "ContentId" },
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.AddTenantIsolation("content", "ContentPagePersonalHighlights");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "ContentPagePersonalHighlights");

            migrationBuilder.DropTable(
                name: "ContentPagePersonalHighlights",
                schema: "content");
        }
    }
}