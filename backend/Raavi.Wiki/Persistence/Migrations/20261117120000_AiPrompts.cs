using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

#nullable disable

namespace Raavi.Wiki.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiPrompts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiPrompts",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Icon = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SystemPrompt = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserPromptTemplate = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    // "Selection", "Page", "Both"
                    InputScope = table.Column<string>(type: "nvarchar(20)", maxLength: 20, unicode: false, nullable: false),
                    // "Analysis", "TextGeneration", "ContentGeneration"
                    OutputType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, unicode: false, nullable: false),
                    AiModel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Temperature = table.Column<double>(type: "float", nullable: true),
                    MaxOutputTokens = table.Column<int>(type: "int", nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    // "All" = all users; "Editors" = write access; "Admins" = admins only
                    AccessLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, unicode: false, nullable: false, defaultValue: "Editors"),
                    AllowOnSelection = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AllowOnPage = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequiresApplyConfirmation = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiPrompts", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.UniqueConstraint("AK_AiPrompts_TenantId_Id", x => new { x.TenantId, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiPrompts_TenantId_IsEnabled_SortOrder",
                schema: "content",
                table: "AiPrompts",
                columns: new[] { "TenantId", "IsEnabled", "SortOrder" });

            migrationBuilder.Sql("ALTER TABLE [content].[AiPrompts] ADD CONSTRAINT [FK_AiPrompts_SystemTenants] FOREIGN KEY ([TenantId]) REFERENCES [system].[Tenants] ([Id]);");
            migrationBuilder.AddTenantIsolation("content", "AiPrompts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTenantIsolation("content", "AiPrompts");
            migrationBuilder.DropTable(name: "AiPrompts", schema: "content");
        }
    }
}
