using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Integrations.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskIssueLinksD4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskIssueLinks",
                schema: "integrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssueId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    IssueKey = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IssueType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Priority = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Assignee = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProjectKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    IssueUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Source = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    StatusFlag = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    SyncState = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    RemoteLinkGlobalId = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    RemoteLinkId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    LastSyncedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastSyncError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SyncAttempts = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UnlinkedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnlinkedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskIssueLinks", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskIssueLinks_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskIssueLinks_IssueConnectors_TenantId_ConnectorId",
                        columns: x => new { x.TenantId, x.ConnectorId },
                        principalSchema: "integrations",
                        principalTable: "IssueConnectors",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskIssueLinks_TenantId_ConnectorId_IssueId_StatusFlag",
                schema: "integrations",
                table: "TaskIssueLinks",
                columns: new[] { "TenantId", "ConnectorId", "IssueId", "StatusFlag" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskIssueLinks_TenantId_SyncState_UpdatedAt",
                schema: "integrations",
                table: "TaskIssueLinks",
                columns: new[] { "TenantId", "SyncState", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskIssueLinks_TenantId_TaskId_ConnectorId_IssueId_StatusFlag",
                schema: "integrations",
                table: "TaskIssueLinks",
                columns: new[] { "TenantId", "TaskId", "ConnectorId", "IssueId", "StatusFlag" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskIssueLinks_TenantId_TaskId_StatusFlag",
                schema: "integrations",
                table: "TaskIssueLinks",
                columns: new[] { "TenantId", "TaskId", "StatusFlag" });

            migrationBuilder.Sql("ALTER TABLE [integrations].[TaskIssueLinks] ADD CONSTRAINT [FK_TaskIssueLinks_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("integrations", "TaskIssueLinks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskIssueLinks",
                schema: "integrations");
        }
    }
}
