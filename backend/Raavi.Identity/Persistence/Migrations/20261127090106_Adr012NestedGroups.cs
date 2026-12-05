using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Identity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Adr012NestedGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentGroupId",
                schema: "identity",
                table: "TenantGroups",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantGroups_TenantId_ParentGroupId",
                schema: "identity",
                table: "TenantGroups",
                columns: new[] { "TenantId", "ParentGroupId" });

            migrationBuilder.AddForeignKey(
                name: "FK_TenantGroups_TenantGroups_TenantId_ParentGroupId",
                schema: "identity",
                table: "TenantGroups",
                columns: new[] { "TenantId", "ParentGroupId" },
                principalSchema: "identity",
                principalTable: "TenantGroups",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantGroups_TenantGroups_TenantId_ParentGroupId",
                schema: "identity",
                table: "TenantGroups");

            migrationBuilder.DropIndex(
                name: "IX_TenantGroups_TenantId_ParentGroupId",
                schema: "identity",
                table: "TenantGroups");

            migrationBuilder.DropColumn(
                name: "ParentGroupId",
                schema: "identity",
                table: "TenantGroups");
        }
    }
}
