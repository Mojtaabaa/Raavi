using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PersonalCalendarLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PersonalCalendarLinks",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "varchar(16)", maxLength: 16, unicode: false, nullable: false),
                    CalendarEmail = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ProtectedAccessToken = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ProtectedRefreshToken = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConnectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalCalendarLinks", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_PersonalCalendarLinks_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalCalendarLinks_TenantId_UserId_Provider",
                schema: "content",
                table: "PersonalCalendarLinks",
                columns: new[] { "TenantId", "UserId", "Provider" },
                unique: true);

            migrationBuilder.Sql("ALTER TABLE [content].[PersonalCalendarLinks] ADD CONSTRAINT [FK_PersonalCalendarLinks_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.Sql("ALTER TABLE [content].[PersonalCalendarLinks] ENABLE ROW LEVEL SECURITY;");
            migrationBuilder.Sql("CREATE SECURITY POLICY [content].[PersonalCalendarLinks_RLS] ADD FILTER PREDICATE [dbo].[fn_TenantFilter]([TenantId]) ON [content].[PersonalCalendarLinks] WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PersonalCalendarLinks", schema: "content");
        }
    }
}
