using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserRecentPageVisits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserRecentPageVisits",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VisitedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRecentPageVisits", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_UserRecentPageVisits_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_UserRecentPageVisits_Content_TenantId_ContentId",
                        columns: x => new { x.TenantId, x.ContentId },
                        principalSchema: "content",
                        principalTable: "Content",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPageVisits_TenantId_ContentId",
                schema: "content",
                table: "UserRecentPageVisits",
                columns: new[] { "TenantId", "ContentId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPageVisits_TenantId_UserId_ContentId",
                schema: "content",
                table: "UserRecentPageVisits",
                columns: new[] { "TenantId", "UserId", "ContentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPageVisits_TenantId_UserId_VisitedAt",
                schema: "content",
                table: "UserRecentPageVisits",
                columns: new[] { "TenantId", "UserId", "VisitedAt" });

            migrationBuilder.AddTenantIsolation("content", "UserRecentPageVisits");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "UserRecentPageVisits");

            migrationBuilder.DropTable(
                name: "UserRecentPageVisits",
                schema: "content");
        }
    }
}