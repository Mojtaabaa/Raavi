using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskViewsIndexC7 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Tasks_TenantId_SpaceId_StartDate_DueDate",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "SpaceId", "StartDate", "DueDate" },
                filter: "[ArchivedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tasks_TenantId_SpaceId_StartDate_DueDate",
                schema: "content",
                table: "Tasks");
        }
    }
}
