using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskRecurrenceE2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecurrenceOccurrence",
                schema: "content",
                table: "Tasks",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecurrenceSeriesId",
                schema: "content",
                table: "Tasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TaskRecurrences",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnchorDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueOffsetDays = table.Column<int>(type: "int", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    Frequency = table.Column<int>(type: "int", nullable: false),
                    Interval = table.Column<int>(type: "int", nullable: false),
                    WeekDays = table.Column<int>(type: "int", nullable: false),
                    Calendar = table.Column<int>(type: "int", nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    Count = table.Column<int>(type: "int", nullable: true),
                    MonthWeek = table.Column<int>(type: "int", nullable: false),
                    LastMaterializedOccurrence = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskRecurrences", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskRecurrences_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskRecurrences_Tasks_TenantId_TaskId",
                        columns: x => new { x.TenantId, x.TaskId },
                        principalSchema: "content",
                        principalTable: "Tasks",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_TenantId_RecurrenceSeriesId_RecurrenceOccurrence",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "RecurrenceSeriesId", "RecurrenceOccurrence" },
                unique: true,
                filter: "[RecurrenceSeriesId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TaskRecurrences_TenantId_Active",
                schema: "content",
                table: "TaskRecurrences",
                columns: new[] { "TenantId", "Active" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskRecurrences_TenantId_TaskId",
                schema: "content",
                table: "TaskRecurrences",
                columns: new[] { "TenantId", "TaskId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Tasks_TenantId_RecurrenceSeriesId",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "RecurrenceSeriesId" },
                principalSchema: "content",
                principalTable: "Tasks",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddTenantIsolation("content", "TaskRecurrences");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Tasks_TenantId_RecurrenceSeriesId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropTable(
                name: "TaskRecurrences",
                schema: "content");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_TenantId_RecurrenceSeriesId_RecurrenceOccurrence",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "RecurrenceOccurrence",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "RecurrenceSeriesId",
                schema: "content",
                table: "Tasks");
        }
    }
}
