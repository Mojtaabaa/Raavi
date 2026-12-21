using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskVisibilityAndNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Number",
                schema: "content",
                table: "Tasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Visibility",
                schema: "content",
                table: "Tasks",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "TaskNumberSequences",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NextNumber = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskNumberSequences", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskNumberSequences_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            // Migrator has no tenant SESSION_CONTEXT; RLS would leave Number NULL for every row.
            migrationBuilder.Sql("ALTER SECURITY POLICY [security].[TenantIsolation] WITH (STATE = OFF);");
            migrationBuilder.Sql(
                """
                ;WITH numbered AS (
                    SELECT Id, TenantId, ROW_NUMBER() OVER (PARTITION BY TenantId ORDER BY CreatedAt, Id) AS rn
                    FROM content.Tasks
                )
                UPDATE t
                SET Number = numbered.rn
                FROM content.Tasks t
                INNER JOIN numbered ON t.Id = numbered.Id;
                """);
            migrationBuilder.Sql("ALTER SECURITY POLICY [security].[TenantIsolation] WITH (STATE = ON);");

            migrationBuilder.AlterColumn<int>(
                name: "Number",
                schema: "content",
                table: "Tasks",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.Sql("ALTER SECURITY POLICY [security].[TenantIsolation] WITH (STATE = OFF);");
            migrationBuilder.Sql(
                """
                INSERT INTO content.TaskNumberSequences (Id, TenantId, NextNumber)
                SELECT NEWID(), t.TenantId, t.MaxNumber + 1
                FROM (
                    SELECT TenantId, MAX(Number) AS MaxNumber
                    FROM content.Tasks
                    GROUP BY TenantId
                ) AS t
                WHERE NOT EXISTS (
                    SELECT 1 FROM content.TaskNumberSequences AS s WHERE s.TenantId = t.TenantId);
                """);
            migrationBuilder.Sql("ALTER SECURITY POLICY [security].[TenantIsolation] WITH (STATE = ON);");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_TenantId_Number",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskNumberSequences_TenantId",
                schema: "content",
                table: "TaskNumberSequences",
                column: "TenantId",
                unique: true);

            migrationBuilder.AddTenantIsolation("content", "TaskNumberSequences");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskNumberSequences",
                schema: "content");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_TenantId_Number",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "Number",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "Visibility",
                schema: "content",
                table: "Tasks");
        }
    }
}