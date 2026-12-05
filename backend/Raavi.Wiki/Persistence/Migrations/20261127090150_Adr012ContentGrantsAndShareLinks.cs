using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Adr012ContentGrantsAndShareLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ContentId",
                schema: "security",
                table: "PermissionGrants",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContentShareLinks",
                schema: "security",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AllowComment = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentShareLinks", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_ContentShareLinks_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_ContentShareLinks_Content_TenantId_ContentId",
                        columns: x => new { x.TenantId, x.ContentId },
                        principalSchema: "content",
                        principalTable: "Content",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PermissionGrants_TenantId_ContentId_Action",
                schema: "security",
                table: "PermissionGrants",
                columns: new[] { "TenantId", "ContentId", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_ContentShareLinks_TenantId_ContentId",
                schema: "security",
                table: "ContentShareLinks",
                columns: new[] { "TenantId", "ContentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ContentShareLinks_TokenHash",
                schema: "security",
                table: "ContentShareLinks",
                column: "TokenHash",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PermissionGrants_Content_TenantId_ContentId",
                schema: "security",
                table: "PermissionGrants",
                columns: new[] { "TenantId", "ContentId" },
                principalSchema: "content",
                principalTable: "Content",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("ALTER TABLE [security].[ContentShareLinks] ADD CONSTRAINT [FK_ContentShareLinks_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("security", "ContentShareLinks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("security", "ContentShareLinks");
            migrationBuilder.DropForeignKey(
                name: "FK_PermissionGrants_Content_TenantId_ContentId",
                schema: "security",
                table: "PermissionGrants");

            migrationBuilder.DropTable(
                name: "ContentShareLinks",
                schema: "security");

            migrationBuilder.DropIndex(
                name: "IX_PermissionGrants_TenantId_ContentId_Action",
                schema: "security",
                table: "PermissionGrants");

            migrationBuilder.DropColumn(
                name: "ContentId",
                schema: "security",
                table: "PermissionGrants");
        }
    }
}
