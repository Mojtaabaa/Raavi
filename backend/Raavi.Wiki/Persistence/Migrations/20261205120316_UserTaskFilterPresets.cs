using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserTaskFilterPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserTaskFilterPresets",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SpaceKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    StatusFilter = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    SourceKind = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    Layout = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    ShowArchived = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserTaskFilterPresets", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_UserTaskFilterPresets_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserTaskFilterPresets_TenantId_UserId",
                schema: "content",
                table: "UserTaskFilterPresets",
                columns: new[] { "TenantId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserTaskFilterPresets_TenantId_UserId_SpaceKey_Name",
                schema: "content",
                table: "UserTaskFilterPresets",
                columns: new[] { "TenantId", "UserId", "SpaceKey", "Name" },
                unique: true,
                filter: "[SpaceKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserTaskFilterPresets_TenantId_UserId_Name",
                schema: "content",
                table: "UserTaskFilterPresets",
                columns: new[] { "TenantId", "UserId", "Name" },
                unique: true,
                filter: "[SpaceKey] IS NULL");

            migrationBuilder.AddTenantIsolation("content", "UserTaskFilterPresets");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "UserTaskFilterPresets");

            migrationBuilder.DropTable(
                name: "UserTaskFilterPresets",
                schema: "content");
        }
    }
}
