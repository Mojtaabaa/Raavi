using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Domain.Common;
using Raavi.Tenancy.Application;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class LegacyWikiAiPromptMigrationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static TenantDto ToTenantDto(IdentityTestKit.TestTenant tenant) =>
        new(tenant.Id, tenant.Code, tenant.Slug, "آزمون", "Test", TenantStatus.Active, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, null);

    [Fact]
    public async Task Migrate_creates_published_prompts_in_prompt_hub()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = fx.TenantScope(ToTenantDto(tenant)))
        {
            var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
            var legacy = WikiAiPrompt.Create(
                "Legacy summariser",
                "From old admin",
                null,
                "ops",
                "You are helpful.",
                "Summarise: {{content}}",
                AiPromptInputScope.Page,
                AiPromptOutputType.TextGeneration,
                null,
                null,
                null,
                AiPromptAccessLevel.All,
                allowOnSelection: false,
                allowOnPage: true,
                requiresApplyConfirmation: false,
                sortOrder: 0,
                adminId,
                now);
            db.AiPrompts.Add(legacy);
            await db.SaveChangesAsync();
        }

        using (var status = await admin.GetAsync("api/v1/admin/legacy-wiki-ai-prompts/status"))
        {
            Assert.Equal(HttpStatusCode.OK, status.StatusCode);
            var body = await status.Content.ReadAsStringAsync();
            Assert.Contains("\"pending\":1", body, StringComparison.Ordinal);
        }

        using var migrate = await admin.PostAsync("api/v1/admin/legacy-wiki-ai-prompts/migrate", new { includeDisabled = false });
        var result = await ReadAsync(migrate);
        Assert.Equal(1, result.GetProperty("migrated").GetInt32());

        var list = await admin.GetJsonAsync("api/v1/prompts?scope=public&q=Legacy%20summariser");
        Assert.Contains(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("title").GetString() == "Legacy summariser");

        using (var again = await admin.PostAsync("api/v1/admin/legacy-wiki-ai-prompts/migrate", new { includeDisabled = false }))
        {
            var skip = await ReadAsync(again);
            Assert.Equal(0, skip.GetProperty("migrated").GetInt32());
            Assert.True(skip.GetProperty("skipped").GetInt32() >= 1);
        }
    }
}