using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class RecentPageTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Recent_visit_touch_lists_page_for_user_only()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var page = Id(await CreatePageAsync(admin, key, "Visited page"));

        using (var touch = await member.SendAsync(HttpMethod.Post, $"api/v1/content/{page}/recent-visit", null, withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.NoContent, touch.StatusCode);
        }

        var mine = await member.GetJsonAsync("api/v1/me/recent-pages");
        Assert.Single(mine.EnumerateArray());

        var other = await admin.GetJsonAsync("api/v1/me/recent-pages");
        Assert.Equal(0, other.GetArrayLength());
    }
}