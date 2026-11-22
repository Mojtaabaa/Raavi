using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskContentLinksD2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskContentLinks",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationshipType = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskContentLinks", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskContentLinks_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskContentLinks_Content_TenantId_ContentId",
                        columns: x => new { x.TenantId, x.ContentId },
                        principalSchema: "content",
                        principalTable: "Content",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskContentLinks_Tasks_TenantId_TaskId",
                        columns: x => new { x.TenantId, x.TaskId },
                        principalSchema: "content",
                        principalTable: "Tasks",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskContentLinks_TenantId_ContentId_TaskId",
                schema: "content",
                table: "TaskContentLinks",
                columns: new[] { "TenantId", "ContentId", "TaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskContentLinks_TenantId_TaskId",
                schema: "content",
                table: "TaskContentLinks",
                columns: new[] { "TenantId", "TaskId" },
                unique: true,
                filter: "[IsPrimary] = CAST(1 AS bit)");

            migrationBuilder.CreateIndex(
                name: "IX_TaskContentLinks_TenantId_TaskId_ContentId",
                schema: "content",
                table: "TaskContentLinks",
                columns: new[] { "TenantId", "TaskId", "ContentId" },
                unique: true);

            migrationBuilder.AddTenantIsolation("content", "TaskContentLinks");

            migrationBuilder.Sql(
                """
                INSERT INTO content.TaskContentLinks (Id, TenantId, TaskId, ContentId, RelationshipType, IsPrimary, CreatedBy, CreatedAt)
                SELECT NEWID(), t.TenantId, t.Id, t.ContentId, 'RelatedTo', CAST(1 AS bit), t.CreatedBy, t.CreatedAt
                FROM content.Tasks t
                WHERE t.ContentId IS NOT NULL
                  AND NOT EXISTS (
                    SELECT 1 FROM content.TaskContentLinks l
                    WHERE l.TenantId = t.TenantId AND l.TaskId = t.Id AND l.ContentId = t.ContentId);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskContentLinks",
                schema: "content");
        }
    }
}
