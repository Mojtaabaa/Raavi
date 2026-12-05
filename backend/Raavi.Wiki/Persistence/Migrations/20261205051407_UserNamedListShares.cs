using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserNamedListShares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserNamedListShares",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GranteeUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserNamedListShares", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_UserNamedListShares_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_UserNamedListShares_UserNamedLists_TenantId_CollectionId",
                        columns: x => new { x.TenantId, x.CollectionId },
                        principalSchema: "content",
                        principalTable: "UserNamedLists",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedListShares_TenantId_CollectionId_GranteeUserId",
                schema: "content",
                table: "UserNamedListShares",
                columns: new[] { "TenantId", "CollectionId", "GranteeUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedListShares_TenantId_GranteeUserId",
                schema: "content",
                table: "UserNamedListShares",
                columns: new[] { "TenantId", "GranteeUserId" });

            migrationBuilder.AddTenantIsolation("content", "UserNamedListShares");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "UserNamedListShares");

            migrationBuilder.DropTable(
                name: "UserNamedListShares",
                schema: "content");
        }
    }
}
