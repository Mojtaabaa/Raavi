using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpaceQualityDailySnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SpaceQualityDailySnapshots",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    ReviewDueCount = table.Column<int>(type: "int", nullable: false),
                    StaleCount = table.Column<int>(type: "int", nullable: false),
                    NearDuplicateCount = table.Column<int>(type: "int", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpaceQualityDailySnapshots", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_SpaceQualityDailySnapshots_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SpaceQualityDailySnapshots_TenantId_SpaceId_Day",
                schema: "content",
                table: "SpaceQualityDailySnapshots",
                columns: new[] { "TenantId", "SpaceId", "Day" },
                unique: true);

            migrationBuilder.AddTenantIsolation("content", "SpaceQualityDailySnapshots");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "SpaceQualityDailySnapshots");

            migrationBuilder.DropTable(
                name: "SpaceQualityDailySnapshots",
                schema: "content");
        }
    }
}
