using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class InboxViewPreferenceTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Inbox_ui_prefs_are_per_user()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);

        using (var put = await member.SendAsync(
                   System.Net.Http.HttpMethod.Put,
                   "api/v1/me/inbox-ui",
                   new { filter = "captures", showArchived = true },
                   withXsrf: true))
        {
            Assert.True(put.IsSuccessStatusCode);
        }

        var mine = await member.GetJsonAsync("api/v1/me/inbox-ui");
        Assert.Equal("captures", mine.GetProperty("filter").GetString());
        Assert.True(mine.GetProperty("showArchived").GetBoolean());

        var other = await admin.GetJsonAsync("api/v1/me/inbox-ui");
        Assert.Equal("all", other.GetProperty("filter").GetString());
    }
}