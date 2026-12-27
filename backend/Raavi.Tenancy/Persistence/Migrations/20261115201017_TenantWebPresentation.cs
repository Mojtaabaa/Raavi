using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Tenancy.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantWebPresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantWebPresentation",
                schema: "system",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PageBodyExtraClass = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: true),
                    PageBodyDirection = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false, collation: "Latin1_General_100_BIN2"),
                    PageBodyExtraCss = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    GoogleAnalyticsMeasurementId = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantWebPresentation", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.ForeignKey(
                        name: "FK_TenantWebPresentation_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "system",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantWebPresentation_TenantId",
                schema: "system",
                table: "TenantWebPresentation",
                column: "TenantId",
                unique: true)
                .Annotation("SqlServer:Clustered", true);

            migrationBuilder.AddTenantIsolation("system", "TenantWebPresentation");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("system", "TenantWebPresentation");

            migrationBuilder.DropTable(
                name: "TenantWebPresentation",
                schema: "system");
        }
    }
}
