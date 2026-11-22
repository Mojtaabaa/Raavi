using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpacePageSidebarPanel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowPageApprovals",
                schema: "spaces",
                table: "Spaces",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowPageGovernance",
                schema: "spaces",
                table: "Spaces",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowPageRelatedTasks",
                schema: "spaces",
                table: "Spaces",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowPageRelationships",
                schema: "spaces",
                table: "Spaces",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ShowPageApprovals", schema: "spaces", table: "Spaces");
            migrationBuilder.DropColumn(name: "ShowPageGovernance", schema: "spaces", table: "Spaces");
            migrationBuilder.DropColumn(name: "ShowPageRelatedTasks", schema: "spaces", table: "Spaces");
            migrationBuilder.DropColumn(name: "ShowPageRelationships", schema: "spaces", table: "Spaces");
        }
    }
}
