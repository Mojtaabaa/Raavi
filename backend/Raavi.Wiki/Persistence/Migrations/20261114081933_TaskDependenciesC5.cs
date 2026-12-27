using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskDependenciesC5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskDependencies",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PredecessorTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SuccessorTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskDependencies", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskDependencies_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskDependencies_Tasks_TenantId_PredecessorTaskId",
                        columns: x => new { x.TenantId, x.PredecessorTaskId },
                        principalSchema: "content",
                        principalTable: "Tasks",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskDependencies_Tasks_TenantId_SuccessorTaskId",
                        columns: x => new { x.TenantId, x.SuccessorTaskId },
                        principalSchema: "content",
                        principalTable: "Tasks",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskDependencies_TenantId_PredecessorTaskId",
                schema: "content",
                table: "TaskDependencies",
                columns: new[] { "TenantId", "PredecessorTaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskDependencies_TenantId_PredecessorTaskId_SuccessorTaskId",
                schema: "content",
                table: "TaskDependencies",
                columns: new[] { "TenantId", "PredecessorTaskId", "SuccessorTaskId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskDependencies_TenantId_SuccessorTaskId",
                schema: "content",
                table: "TaskDependencies",
                columns: new[] { "TenantId", "SuccessorTaskId" });

            migrationBuilder.AddTenantIsolation("content", "TaskDependencies");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "TaskDependencies");

            migrationBuilder.DropTable(
                name: "TaskDependencies",
                schema: "content");
        }
    }
}
