using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.AI.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskSearchIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TaskId",
                schema: "ai",
                table: "Chunks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "IndexedTasks",
                schema: "ai",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    EmbeddingModel = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IndexedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndexedTasks", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_IndexedTasks_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chunks_TenantId_TaskId_Position",
                schema: "ai",
                table: "Chunks",
                columns: new[] { "TenantId", "TaskId", "Position" },
                unique: true,
                filter: "[TaskId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IndexedTasks_TenantId_TaskId",
                schema: "ai",
                table: "IndexedTasks",
                columns: new[] { "TenantId", "TaskId" },
                unique: true);

            migrationBuilder.AddTenantIsolation("ai", "IndexedTasks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IndexedTasks",
                schema: "ai");

            migrationBuilder.DropIndex(
                name: "IX_Chunks_TenantId_TaskId_Position",
                schema: "ai",
                table: "Chunks");

            migrationBuilder.DropColumn(
                name: "TaskId",
                schema: "ai",
                table: "Chunks");
        }
    }
}