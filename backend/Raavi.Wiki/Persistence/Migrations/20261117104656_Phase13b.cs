using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase13b : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── BlogsAndShortcuts ────────────────────────────────────────────
            migrationBuilder.CreateTable(
                name: "SpaceShortcuts",
                schema: "spaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Href = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Icon = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpaceShortcuts", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_SpaceShortcuts_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_SpaceShortcuts_Spaces_SpaceId",
                        column: x => x.SpaceId,
                        principalSchema: "spaces",
                        principalTable: "Spaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SpaceShortcuts_TenantId_SpaceId_Order",
                schema: "spaces",
                table: "SpaceShortcuts",
                columns: new[] { "TenantId", "SpaceId", "Order" });

            migrationBuilder.Sql("ALTER TABLE [spaces].[SpaceShortcuts] ADD CONSTRAINT [FK_SpaceShortcuts_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("spaces", "SpaceShortcuts");

            migrationBuilder.CreateTable(
                name: "BlogMeta",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Featured = table.Column<bool>(type: "bit", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlogMeta", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_BlogMeta_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_BlogMeta_Content_ContentId",
                        column: x => x.ContentId,
                        principalSchema: "content",
                        principalTable: "Content",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BlogMeta_ContentId",
                schema: "content",
                table: "BlogMeta",
                column: "ContentId",
                unique: true);

            migrationBuilder.Sql("ALTER TABLE [content].[BlogMeta] ADD CONSTRAINT [FK_BlogMeta_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("content", "BlogMeta");

            // ── AttachmentsS3 ────────────────────────────────────────────────
            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                schema: "content",
                table: "Attachments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AlterColumn<byte[]>(
                name: "Data",
                schema: "content",
                table: "Attachments",
                type: "varbinary(max)",
                nullable: true,
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)");

            // ── PushSubscriptions ────────────────────────────────────────────
            migrationBuilder.AddColumn<bool>(
                name: "BrowserPushEnabled",
                schema: "content",
                table: "NotificationPreferences",
                type: "bit",
                nullable: false,
                defaultValue: true);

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
                    table.PrimaryKey("PK_PushSubscriptions", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_PushSubscriptions_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_TenantId_UserId_Endpoint",
                schema: "content",
                table: "PushSubscriptions",
                columns: new[] { "TenantId", "UserId", "Endpoint" },
                unique: true);

            migrationBuilder.Sql("ALTER TABLE [content].[PushSubscriptions] ADD CONSTRAINT [FK_PushSubscriptions_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("content", "PushSubscriptions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "PushSubscriptions");
            migrationBuilder.DropTable(name: "PushSubscriptions", schema: "content");
            migrationBuilder.DropTenantIsolation("content", "BlogMeta");
            migrationBuilder.DropTable(name: "BlogMeta", schema: "content");
            migrationBuilder.DropTenantIsolation("spaces", "SpaceShortcuts");
            migrationBuilder.DropTable(name: "SpaceShortcuts", schema: "spaces");

            migrationBuilder.DropColumn(name: "StorageKey", schema: "content", table: "Attachments");
            migrationBuilder.DropColumn(name: "BrowserPushEnabled", schema: "content", table: "NotificationPreferences");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Data",
                schema: "content",
                table: "Attachments",
                type: "varbinary(max)",
                nullable: false,
                defaultValue: Array.Empty<byte>(),
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)",
                oldNullable: true);
        }
    }
}
