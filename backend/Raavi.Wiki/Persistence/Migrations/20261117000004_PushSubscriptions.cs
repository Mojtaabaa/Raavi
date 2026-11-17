using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PushSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // BrowserPushEnabled flag on existing NotificationPreferences.
            migrationBuilder.AddColumn<bool>(
                name: "BrowserPushEnabled",
                schema: "content",
                table: "NotificationPreferences",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Web Push subscription registry (RFC 8030): one row per browser tab subscription.
            migrationBuilder.CreateTable(
                name: "PushSubscriptions",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Endpoint = table.Column<string>(type: "varchar(2048)", maxLength: 2048, unicode: false, nullable: false),
                    P256dh = table.Column<string>(type: "varchar(512)", maxLength: 512, unicode: false, nullable: false),
                    Auth = table.Column<string>(type: "varchar(512)", maxLength: 512, unicode: false, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_TenantId_UserId_Endpoint",
                schema: "content",
                table: "PushSubscriptions",
                columns: ["TenantId", "UserId", "Endpoint"],
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PushSubscriptions", schema: "content");

            migrationBuilder.DropColumn(
                name: "BrowserPushEnabled",
                schema: "content",
                table: "NotificationPreferences");
        }
    }
}
