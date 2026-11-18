using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PageViewBuckets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.CreateTable(
                name: "PageViewBuckets",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BucketHour = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Views = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageViewBuckets", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PageViewBuckets_TenantId_ContentId_BucketHour",
                schema: "content",
                table: "PageViewBuckets",
                columns: new[] { "TenantId", "ContentId", "BucketHour" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PageViewBuckets_TenantId_BucketHour",
                schema: "content",
                table: "PageViewBuckets",
                columns: new[] { "TenantId", "BucketHour" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);
            migrationBuilder.DropTable(name: "PageViewBuckets", schema: "content");
        }
    }
}
