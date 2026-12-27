using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskWorkflowFoundationC1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "StatusId",
                schema: "content",
                table: "Tasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WorkflowDefinitionId",
                schema: "content",
                table: "Tasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkflowVersion",
                schema: "content",
                table: "Tasks",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TaskWorkflowDefinitions",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LatestPublishedVersion = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskWorkflowDefinitions", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskWorkflowDefinitions_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskWorkflowDefinitions_Spaces_TenantId_SpaceId",
                        columns: x => new { x.TenantId, x.SpaceId },
                        principalSchema: "spaces",
                        principalTable: "Spaces",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaskWorkflowVersions",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskWorkflowVersions", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskWorkflowVersions_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskWorkflowVersions_TaskWorkflowDefinitions_TenantId_DefinitionId",
                        columns: x => new { x.TenantId, x.DefinitionId },
                        principalSchema: "content",
                        principalTable: "TaskWorkflowDefinitions",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaskWorkflowStatuses",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Category = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Color = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    RequiresCompleteGuards = table.Column<bool>(type: "bit", nullable: false),
                    IsInitial = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskWorkflowStatuses", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskWorkflowStatuses_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskWorkflowStatuses_TaskWorkflowVersions_TenantId_VersionId",
                        columns: x => new { x.TenantId, x.VersionId },
                        principalSchema: "content",
                        principalTable: "TaskWorkflowVersions",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaskWorkflowTransitions",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToStatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    RequiredPermission = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskWorkflowTransitions", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_TaskWorkflowTransitions_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.ForeignKey(
                        name: "FK_TaskWorkflowTransitions_TaskWorkflowStatuses_TenantId_FromStatusId",
                        columns: x => new { x.TenantId, x.FromStatusId },
                        principalSchema: "content",
                        principalTable: "TaskWorkflowStatuses",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskWorkflowTransitions_TaskWorkflowStatuses_TenantId_ToStatusId",
                        columns: x => new { x.TenantId, x.ToStatusId },
                        principalSchema: "content",
                        principalTable: "TaskWorkflowStatuses",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskWorkflowTransitions_TaskWorkflowVersions_TenantId_VersionId",
                        columns: x => new { x.TenantId, x.VersionId },
                        principalSchema: "content",
                        principalTable: "TaskWorkflowVersions",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_TenantId_SpaceId_StatusId",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "SpaceId", "StatusId" },
                filter: "[ArchivedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_TenantId_StatusId",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "StatusId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskWorkflowDefinitions_TenantId_SpaceId",
                schema: "content",
                table: "TaskWorkflowDefinitions",
                columns: new[] { "TenantId", "SpaceId" },
                unique: true,
                filter: "[IsEnabled] = CAST(1 AS bit)");

            migrationBuilder.CreateIndex(
                name: "IX_TaskWorkflowStatuses_TenantId_VersionId_Key",
                schema: "content",
                table: "TaskWorkflowStatuses",
                columns: new[] { "TenantId", "VersionId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskWorkflowTransitions_TenantId_FromStatusId",
                schema: "content",
                table: "TaskWorkflowTransitions",
                columns: new[] { "TenantId", "FromStatusId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskWorkflowTransitions_TenantId_ToStatusId",
                schema: "content",
                table: "TaskWorkflowTransitions",
                columns: new[] { "TenantId", "ToStatusId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskWorkflowTransitions_TenantId_VersionId_FromStatusId_ToStatusId",
                schema: "content",
                table: "TaskWorkflowTransitions",
                columns: new[] { "TenantId", "VersionId", "FromStatusId", "ToStatusId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskWorkflowVersions_TenantId_DefinitionId_Version",
                schema: "content",
                table: "TaskWorkflowVersions",
                columns: new[] { "TenantId", "DefinitionId", "Version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_TaskWorkflowStatuses_TenantId_StatusId",
                schema: "content",
                table: "Tasks",
                columns: new[] { "TenantId", "StatusId" },
                principalSchema: "content",
                principalTable: "TaskWorkflowStatuses",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            // raavi:rls-patched — tenant FKs and Row-Level Security (TENANT_ISOLATION.md)
            migrationBuilder.Sql("ALTER TABLE [content].[TaskWorkflowDefinitions] ADD CONSTRAINT [FK_TaskWorkflowDefinitions_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [content].[TaskWorkflowVersions] ADD CONSTRAINT [FK_TaskWorkflowVersions_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [content].[TaskWorkflowStatuses] ADD CONSTRAINT [FK_TaskWorkflowStatuses_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [content].[TaskWorkflowTransitions] ADD CONSTRAINT [FK_TaskWorkflowTransitions_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("content", "TaskWorkflowDefinitions");
            migrationBuilder.AddTenantIsolation("content", "TaskWorkflowVersions");
            migrationBuilder.AddTenantIsolation("content", "TaskWorkflowStatuses");
            migrationBuilder.AddTenantIsolation("content", "TaskWorkflowTransitions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_TaskWorkflowStatuses_TenantId_StatusId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropTenantIsolation("content", "TaskWorkflowTransitions");
            migrationBuilder.DropTenantIsolation("content", "TaskWorkflowStatuses");
            migrationBuilder.DropTenantIsolation("content", "TaskWorkflowVersions");
            migrationBuilder.DropTenantIsolation("content", "TaskWorkflowDefinitions");

            migrationBuilder.DropTable(
                name: "TaskWorkflowTransitions",
                schema: "content");

            migrationBuilder.DropTable(
                name: "TaskWorkflowStatuses",
                schema: "content");

            migrationBuilder.DropTable(
                name: "TaskWorkflowVersions",
                schema: "content");

            migrationBuilder.DropTable(
                name: "TaskWorkflowDefinitions",
                schema: "content");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_TenantId_SpaceId_StatusId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_TenantId_StatusId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "StatusId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "WorkflowDefinitionId",
                schema: "content",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "WorkflowVersion",
                schema: "content",
                table: "Tasks");
        }
    }
}
