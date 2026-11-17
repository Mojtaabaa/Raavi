using Microsoft.EntityFrameworkCore.Migrations;
using Raavi.Infrastructure.Persistence;

namespace Raavi.Wiki.Persistence.Migrations;

public partial class AiPromptExecutions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.CreateTable(
            name: "AiPromptExecutions",
            schema: "content",
            columns: t => new
            {
                Id = t.Column<Guid>(nullable: false),
                TenantId = t.Column<Guid>(nullable: false),
                PromptId = t.Column<Guid>(nullable: false),
                UserId = t.Column<Guid>(nullable: false),
                InputScope = t.Column<string>(maxLength: 20, unicode: false, nullable: false),
                PageId = t.Column<Guid>(nullable: true),
                InputLength = t.Column<int>(nullable: false),
                OutputLength = t.Column<int>(nullable: false),
                PromptTokens = t.Column<int>(nullable: false),
                CompletionTokens = t.Column<int>(nullable: false),
                ExecutedAt = t.Column<DateTimeOffset>(nullable: false),
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_AiPromptExecutions", x => x.Id)
                    .Annotation("SqlServer:Clustered", false);
                t.UniqueConstraint("AK_AiPromptExecutions_TenantId_Id", x => new { x.TenantId, x.Id })
                    .Annotation("SqlServer:Clustered", true);
                t.ForeignKey("FK_AiPromptExecutions_Tenants", x => x.TenantId, principalSchema: "system", principalTable: "Tenants", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                t.ForeignKey("FK_AiPromptExecutions_AiPrompts", x => x.PromptId, principalSchema: "content", principalTable: "AiPrompts", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AiPromptExecutions_TenantId_ExecutedAt",
            schema: "content",
            table: "AiPromptExecutions",
            columns: ["TenantId", "ExecutedAt"]);

        migrationBuilder.CreateIndex(
            name: "IX_AiPromptExecutions_PromptId_ExecutedAt",
            schema: "content",
            table: "AiPromptExecutions",
            columns: ["PromptId", "ExecutedAt"]);

        migrationBuilder.AddTenantIsolation(schema: "content", table: "AiPromptExecutions");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.DropTable(name: "AiPromptExecutions", schema: "content");
    }
}
