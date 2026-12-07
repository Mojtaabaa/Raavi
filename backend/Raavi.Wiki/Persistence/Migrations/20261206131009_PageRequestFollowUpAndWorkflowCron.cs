using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PageRequestFollowUpAndWorkflowCron : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ScheduleCron",
                schema: "content",
                table: "Workflows",
                type: "varchar(100)",
                unicode: false,
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestFormApprovalGroupIdsJson",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RequestFormApprovalNote",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RequestFormApprovalUserIdsJson",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RequestFormPlaybookJson",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "RequestFormRequestApproval",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScheduleCron",
                schema: "content",
                table: "Workflows");

            migrationBuilder.DropColumn(
                name: "RequestFormApprovalGroupIdsJson",
                schema: "content",
                table: "SpacePageFieldSchemas");

            migrationBuilder.DropColumn(
                name: "RequestFormApprovalNote",
                schema: "content",
                table: "SpacePageFieldSchemas");

            migrationBuilder.DropColumn(
                name: "RequestFormApprovalUserIdsJson",
                schema: "content",
                table: "SpacePageFieldSchemas");

            migrationBuilder.DropColumn(
                name: "RequestFormPlaybookJson",
                schema: "content",
                table: "SpacePageFieldSchemas");

            migrationBuilder.DropColumn(
                name: "RequestFormRequestApproval",
                schema: "content",
                table: "SpacePageFieldSchemas");
        }
    }
}
