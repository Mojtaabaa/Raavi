using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpacePresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PageBodyDirection",
                schema: "spaces",
                table: "Spaces",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "auto");

            migrationBuilder.AddColumn<string>(
                name: "PageBodyExtraClass",
                schema: "spaces",
                table: "Spaces",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PageBodyDirection",
                schema: "spaces",
                table: "Spaces");

            migrationBuilder.DropColumn(
                name: "PageBodyExtraClass",
                schema: "spaces",
                table: "Spaces");
        }
    }
}
