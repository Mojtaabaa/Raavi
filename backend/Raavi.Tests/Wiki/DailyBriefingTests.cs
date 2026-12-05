using System.Globalization;
using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class DailyBriefingTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private const string Url = "https://ai.example.test/v1";

    [Fact]
    public async Task Daily_briefing_requires_ai_configuration()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        using var r = await admin.PostAsync("api/v1/ai/daily-briefing", new { locale = "en" });
        await Browser.AssertStatusAsync(r, HttpStatusCode.Conflict, "ai.not_configured");
    }

    [Fact]
    public async Task Daily_briefing_sends_acl_safe_facts_to_the_model()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = "sk-" + Guid.NewGuid().ToString("N");
        using (await admin.PutAsync("api/v1/ai/settings", new { enabled = true, baseUrl = Url, model = "brief", apiKey = key, monthlyTokenCap = 0, maxOutputTokens = 400 }))
        {
        }

        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var spaceKey = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new
        {
            title = "Ship briefing feature",
            dueDate = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            assignees = new[] { new { userId = memberId, role = "Responsible", isPrimary = true } },
        }))
        {
        }

        fx.Ai.Reply = "• Focus on the briefing task today.";
        using var ok = await member.PostAsync("api/v1/ai/daily-briefing", new { locale = "en" });
        var body = await ReadAsync(ok);
        Assert.Equal("• Focus on the briefing task today.", body.GetProperty("text").GetString());

        var call = Assert.Single(fx.Ai.Calls, c => c.Authorization == $"Bearer {key}");
        Assert.Contains("Ship briefing feature", call.Body.ToString(), StringComparison.Ordinal);
    }
}