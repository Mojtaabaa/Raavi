using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Migration.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfluenceConnectionDeltaSync : Microsoft.EntityFrameworkCore.Migrations.Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastDeltaSyncAt",
                schema: "migration",
                table: "ConfluenceConnections",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SyncKeyMapJson",
                schema: "migration",
                table: "ConfluenceConnections",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SyncSpacesJson",
                schema: "migration",
                table: "ConfluenceConnections",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastDeltaSyncAt",
                schema: "migration",
                table: "ConfluenceConnections");

            migrationBuilder.DropColumn(
                name: "SyncKeyMapJson",
                schema: "migration",
                table: "ConfluenceConnections");

            migrationBuilder.DropColumn(
                name: "SyncSpacesJson",
                schema: "migration",
                table: "ConfluenceConnections");
        }
    }
}
