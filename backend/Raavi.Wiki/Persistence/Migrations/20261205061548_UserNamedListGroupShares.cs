using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserNamedListGroupShares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserNamedListGroupShares",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GranteeGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserNamedListGroupShares", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_UserNamedListGroupShares_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_UserNamedListGroupShares_UserNamedLists_TenantId_CollectionId",
                        columns: x => new { x.TenantId, x.CollectionId },
                        principalSchema: "content",
                        principalTable: "UserNamedLists",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedListGroupShares_TenantId_CollectionId_GranteeGroupId",
                schema: "content",
                table: "UserNamedListGroupShares",
                columns: new[] { "TenantId", "CollectionId", "GranteeGroupId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedListGroupShares_TenantId_GranteeGroupId",
                schema: "content",
                table: "UserNamedListGroupShares",
                columns: new[] { "TenantId", "GranteeGroupId" });

            migrationBuilder.AddTenantIsolation("content", "UserNamedListGroupShares");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "UserNamedListGroupShares");

            migrationBuilder.DropTable(
                name: "UserNamedListGroupShares",
                schema: "content");
        }
    }
}
