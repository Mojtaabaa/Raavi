using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InboxViewPreferencesAndUserCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InboxViewPreferences",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Filter = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    ShowArchived = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxViewPreferences", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_InboxViewPreferences_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateTable(
                name: "UserNamedLists",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserNamedLists", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_UserNamedLists_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateTable(
                name: "UserNamedListItems",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemKind = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserNamedListItems", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_UserNamedListItems_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_UserNamedListItems_UserNamedLists_TenantId_CollectionId",
                        columns: x => new { x.TenantId, x.CollectionId },
                        principalSchema: "content",
                        principalTable: "UserNamedLists",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InboxViewPreferences_TenantId_UserId",
                schema: "content",
                table: "InboxViewPreferences",
                columns: new[] { "TenantId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedListItems_TenantId_CollectionId_ItemKind_TargetId",
                schema: "content",
                table: "UserNamedListItems",
                columns: new[] { "TenantId", "CollectionId", "ItemKind", "TargetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedListItems_TenantId_CollectionId_SortOrder",
                schema: "content",
                table: "UserNamedListItems",
                columns: new[] { "TenantId", "CollectionId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_UserNamedLists_TenantId_UserId",
                schema: "content",
                table: "UserNamedLists",
                columns: new[] { "TenantId", "UserId" });

            migrationBuilder.AddTenantIsolation("content", "InboxViewPreferences");
            migrationBuilder.AddTenantIsolation("content", "UserNamedLists");
            migrationBuilder.AddTenantIsolation("content", "UserNamedListItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "UserNamedListItems");
            migrationBuilder.DropTenantIsolation("content", "UserNamedLists");
            migrationBuilder.DropTenantIsolation("content", "InboxViewPreferences");

            migrationBuilder.DropTable(
                name: "InboxViewPreferences",
                schema: "content");

            migrationBuilder.DropTable(
                name: "UserNamedListItems",
                schema: "content");

            migrationBuilder.DropTable(
                name: "UserNamedLists",
                schema: "content");
        }
    }
}
