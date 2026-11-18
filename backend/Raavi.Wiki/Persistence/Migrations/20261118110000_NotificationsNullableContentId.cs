using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationsNullableContentId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Content_TenantId_ContentId",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_ContentId",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AlterColumn<Guid>(
                name: "ContentId",
                schema: "content",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_ContentId",
                schema: "content",
                table: "Notifications",
                columns: new[] { "TenantId", "ContentId" },
                filter: "[ContentId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_ContentId",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AlterColumn<Guid>(
                name: "ContentId",
                schema: "content",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_ContentId",
                schema: "content",
                table: "Notifications",
                columns: new[] { "TenantId", "ContentId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Content_TenantId_ContentId",
                schema: "content",
                table: "Notifications",
                columns: new[] { "TenantId", "ContentId" },
                principalSchema: "content",
                principalTable: "Content",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
