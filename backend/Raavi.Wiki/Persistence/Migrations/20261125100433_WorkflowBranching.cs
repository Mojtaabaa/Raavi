using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkflowBranching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ConditionsMatchAll",
                schema: "content",
                table: "Workflows",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "ElseActionsJson",
                schema: "content",
                table: "Workflows",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConditionsMatchAll",
                schema: "content",
                table: "Workflows");

            migrationBuilder.DropColumn(
                name: "ElseActionsJson",
                schema: "content",
                table: "Workflows");
        }
    }
}
