using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class HomeLayoutTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Home_layout_is_per_user_and_persists_widget_toggles()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);

        using (var put = await member.SendAsync(
                   HttpMethod.Put,
                   "api/v1/me/home-layout",
                   new { widgets = new { myDay = false, spaces = true } },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        var mine = await member.GetJsonAsync("api/v1/me/home-layout");
        Assert.False(mine.GetProperty("widgets").GetProperty("myDay").GetBoolean());
        Assert.True(mine.GetProperty("widgets").GetProperty("spaces").GetBoolean());
        Assert.True(mine.GetProperty("widgets").GetProperty("favorites").GetBoolean());

        var other = await admin.GetJsonAsync("api/v1/me/home-layout");
        Assert.True(other.GetProperty("widgets").GetProperty("myDay").GetBoolean());
    }

    [Fact]
    public async Task Merge_overlays_client_widget_keys()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();

        using (var merge = await admin.SendAsync(
                   HttpMethod.Put,
                   "api/v1/me/home-layout/merge",
                   new { widgets = new { captures = false, recentActivity = false } },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, merge.StatusCode);
        }

        var layout = await admin.GetJsonAsync("api/v1/me/home-layout");
        var widgets = layout.GetProperty("widgets");
        Assert.False(widgets.GetProperty("captures").GetBoolean());
        Assert.False(widgets.GetProperty("recentActivity").GetBoolean());
    }
}