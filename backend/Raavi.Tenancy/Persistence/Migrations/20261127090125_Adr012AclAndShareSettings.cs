using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Tenancy.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Adr012AclAndShareSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AclRevision",
                schema: "system",
                table: "TenantSettings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "AllowShareLinks",
                schema: "system",
                table: "TenantSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AclRevision",
                schema: "system",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "AllowShareLinks",
                schema: "system",
                table: "TenantSettings");
        }
    }
}
