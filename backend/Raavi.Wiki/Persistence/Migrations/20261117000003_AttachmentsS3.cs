using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AttachmentsS3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // StorageKey: object-storage key for S3-backed attachments (Phase 7).
            // NULL = bytes in Data column (SQL, Phase 4); NOT NULL = bytes in S3.
            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                schema: "content",
                table: "Attachments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            // Data becomes nullable now that bytes may live in S3.
            migrationBuilder.AlterColumn<byte[]>(
                name: "Data",
                schema: "content",
                table: "Attachments",
                type: "varbinary(max)",
                nullable: true,
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StorageKey",
                schema: "content",
                table: "Attachments");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Data",
                schema: "content",
                table: "Attachments",
                type: "varbinary(max)",
                nullable: false,
                defaultValue: Array.Empty<byte>(),
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)",
                oldNullable: true);
        }
    }
}
