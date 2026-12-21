using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkTaskPrimaryCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PrimaryCategoryId",
                schema: "content",
                table: "Tasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_TenantId_PrimaryCategoryId",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "PrimaryCategoryId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_TaskCategories_TenantId_PrimaryCategoryId",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "PrimaryCategoryId" },
                principalSchema: "content",
                principalTable: "TaskCategories",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_TaskCategories_TenantId_PrimaryCategoryId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_TenantId_PrimaryCategoryId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "PrimaryCategoryId",
                schema: "content",
                table: "Tasks");
        }
    }
}
