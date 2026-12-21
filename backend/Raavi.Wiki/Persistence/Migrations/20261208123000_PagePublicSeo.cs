using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public class PagePublicSeo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CanonicalUrl",
                schema: "content",
                table: "PagePublicSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OgImageUrl",
                schema: "content",
                table: "PagePublicSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RobotsNoArchive",
                schema: "content",
                table: "PagePublicSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SeoTitle",
                schema: "content",
                table: "PagePublicSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultOgImageUrl",
                schema: "content",
                table: "SpacePublicPortals",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SeoSiteName",
                schema: "content",
                table: "SpacePublicPortals",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanonicalUrl",
                schema: "content",
                table: "PagePublicSettings");

            migrationBuilder.DropColumn(
                name: "OgImageUrl",
                schema: "content",
                table: "PagePublicSettings");

            migrationBuilder.DropColumn(
                name: "RobotsNoArchive",
                schema: "content",
                table: "PagePublicSettings");

            migrationBuilder.DropColumn(
                name: "SeoTitle",
                schema: "content",
                table: "PagePublicSettings");

            migrationBuilder.DropColumn(
                name: "DefaultOgImageUrl",
                schema: "content",
                table: "SpacePublicPortals");

            migrationBuilder.DropColumn(
                name: "SeoSiteName",
                schema: "content",
                table: "SpacePublicPortals");
        }
    }
}