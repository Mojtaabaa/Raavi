using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContentGovernanceRecordKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecordKind",
                schema: "content",
                table: "ContentGovernance",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: true,
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateIndex(
                name: "IX_ContentGovernance_TenantId_RecordKind_LifecycleStatus",
                schema: "content",
                table: "ContentGovernance",
                columns: new[] { "TenantId", "RecordKind", "LifecycleStatus" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ContentGovernance_TenantId_RecordKind_LifecycleStatus",
                schema: "content",
                table: "ContentGovernance");

            migrationBuilder.DropColumn(
                name: "RecordKind",
                schema: "content",
                table: "ContentGovernance");
        }
    }
}
