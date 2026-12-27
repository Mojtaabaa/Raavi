using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalChains : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_ApprovalAssignments",
                schema: "content",
                table: "ApprovalAssignments");

            migrationBuilder.AddColumn<int>(
                name: "CurrentStepIndex",
                schema: "content",
                table: "ApprovalRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FlowKind",
                schema: "content",
                table: "ApprovalRequests",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "StepsJson",
                schema: "content",
                table: "ApprovalRequests",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StepIndex",
                schema: "content",
                table: "ApprovalAssignments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApprovalAssignments",
                schema: "content",
                table: "ApprovalAssignments",
                columns: new[] { "TenantId", "RequestId", "StepIndex", "UserId" })
                .Annotation("SqlServer:Clustered", true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_ApprovalAssignments",
                schema: "content",
                table: "ApprovalAssignments");

            migrationBuilder.DropColumn(
                name: "CurrentStepIndex",
                schema: "content",
                table: "ApprovalRequests");

            migrationBuilder.DropColumn(
                name: "FlowKind",
                schema: "content",
                table: "ApprovalRequests");

            migrationBuilder.DropColumn(
                name: "StepsJson",
                schema: "content",
                table: "ApprovalRequests");

            migrationBuilder.DropColumn(
                name: "StepIndex",
                schema: "content",
                table: "ApprovalAssignments");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApprovalAssignments",
                schema: "content",
                table: "ApprovalAssignments",
                columns: new[] { "TenantId", "RequestId", "UserId" })
                .Annotation("SqlServer:Clustered", true);
        }
    }
}
