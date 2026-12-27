using System.Net;
using System.Text.Json;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;

namespace Raavi.Tests.Tenancy;

[Collection(SqlTestGroup.Name)]
public sealed class TenantFeatureTests(SqlServerFixture fx)
{
    private readonly IdentityTestKit _kit = new(fx);

    [Fact]
    public async Task Disabling_tasks_blocks_task_api_and_updates_host_context()
    {
        var (tenant, admin, _) = await _kit.TenantWithAdminAsync();
        var member = await _kit.AddMemberAsync(tenant, admin);
        var browser = member.Member;

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("api/v1/tasks/mine")).StatusCode);

        using var put = await admin.PutAsync("api/v1/tenant/features", new { disabled = new[] { "Tasks" } });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var saved = JsonDocument.Parse(await put.Content.ReadAsStringAsync()).RootElement;
        Assert.Contains("Tasks", saved.GetProperty("disabled").EnumerateArray().Select(e => e.GetString()));
        Assert.False(saved.GetProperty("effective").GetProperty("Tasks").GetBoolean());

        using var blocked = await browser.GetAsync("api/v1/tasks/mine");
        Assert.Equal(HttpStatusCode.NotFound, blocked.StatusCode);
        Assert.Contains("feature.disabled", await blocked.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var ctx = await browser.GetJsonAsync("api/v1/host/context");
        Assert.False(ctx.GetProperty("tenant").GetProperty("features").GetProperty("Tasks").GetBoolean());
    }

    [Fact]
    public async Task Tenant_features_settings_require_administrator()
    {
        var (tenant, admin, _) = await _kit.TenantWithAdminAsync();
        var member = await _kit.AddMemberAsync(tenant, admin);
        using var get = await member.Member.GetAsync("api/v1/tenant/features");
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);

        using var put = await member.Member.PutAsync("api/v1/tenant/features", new { disabled = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("api/v1/tenant/features")).StatusCode);
    }
}