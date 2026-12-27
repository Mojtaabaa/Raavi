using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.AI.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiHandoff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HandoffProviders",
                schema: "ai",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Icon = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    OpenMode = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoffProviders", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_HandoffProviders_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateTable(
                name: "HandoffUserPreferences",
                schema: "ai",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreferredProviderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastProviderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultPrompt = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    ConfirmBeforeTransfer = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoffUserPreferences", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_HandoffUserPreferences_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HandoffProviders_TenantId_Name",
                schema: "ai",
                table: "HandoffProviders",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HandoffProviders_TenantId_SortOrder",
                schema: "ai",
                table: "HandoffProviders",
                columns: new[] { "TenantId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_HandoffUserPreferences_TenantId_UserId",
                schema: "ai",
                table: "HandoffUserPreferences",
                columns: new[] { "TenantId", "UserId" },
                unique: true);

            migrationBuilder.Sql("ALTER TABLE [ai].[HandoffProviders] ADD CONSTRAINT [FK_HandoffProviders_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [ai].[HandoffUserPreferences] ADD CONSTRAINT [FK_HandoffUserPreferences_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("ai", "HandoffProviders");
            migrationBuilder.AddTenantIsolation("ai", "HandoffUserPreferences");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("ai", "HandoffUserPreferences");
            migrationBuilder.DropTenantIsolation("ai", "HandoffProviders");

            migrationBuilder.DropTable(
                name: "HandoffProviders",
                schema: "ai");

            migrationBuilder.DropTable(
                name: "HandoffUserPreferences",
                schema: "ai");
        }
    }
}
