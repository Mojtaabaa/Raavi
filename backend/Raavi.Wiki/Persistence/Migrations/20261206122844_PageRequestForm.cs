using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PageRequestForm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequestFormEnabled",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "RequestFormParentId",
                schema: "content",
                table: "SpacePageFieldSchemas",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequestFormEnabled",
                schema: "content",
                table: "SpacePageFieldSchemas");

            migrationBuilder.DropColumn(
                name: "RequestFormParentId",
                schema: "content",
                table: "SpacePageFieldSchemas");
        }
    }
}
