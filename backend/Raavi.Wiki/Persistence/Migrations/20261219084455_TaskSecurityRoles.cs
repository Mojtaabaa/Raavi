using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskSecurityRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskCustomRoles",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PermissionsCsv = table.Column<string>(type: "varchar(2000)", unicode: false, maxLength: 2000, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskCustomRoles", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskCustomRoles_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateTable(
                name: "TaskPrincipalRoleAssignments",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleKind = table.Column<int>(type: "int", nullable: false),
                    BuiltinRoleKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    CustomRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Scope = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskPrincipalRoleAssignments", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskPrincipalRoleAssignments_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskPrincipalRoleAssignments_TaskCategories_TenantId_CategoryId",
                        columns: x => new { x.TenantId, x.CategoryId },
                        principalSchema: "content",
                        principalTable: "TaskCategories",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskPrincipalRoleAssignments_TaskCustomRoles_TenantId_CustomRoleId",
                        columns: x => new { x.TenantId, x.CustomRoleId },
                        principalSchema: "content",
                        principalTable: "TaskCustomRoles",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskCustomRoles_TenantId_Name",
                schema: "content",
                table: "TaskCustomRoles",
                columns: new[] { "TenantId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskPrincipalRoleAssignments_TenantId_CategoryId",
                schema: "content",
                table: "TaskPrincipalRoleAssignments",
                columns: new[] { "TenantId", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskPrincipalRoleAssignments_TenantId_CustomRoleId",
                schema: "content",
                table: "TaskPrincipalRoleAssignments",
                columns: new[] { "TenantId", "CustomRoleId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskPrincipalRoleAssignments_TenantId_UserId",
                schema: "content",
                table: "TaskPrincipalRoleAssignments",
                columns: new[] { "TenantId", "UserId" });

            migrationBuilder.AddTenantIsolation("content", "TaskCustomRoles");
            migrationBuilder.AddTenantIsolation("content", "TaskPrincipalRoleAssignments");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskPrincipalRoleAssignments",
                schema: "content");

            migrationBuilder.DropTable(
                name: "TaskCustomRoles",
                schema: "content");
        }
    }
}
