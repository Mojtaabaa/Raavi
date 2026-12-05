using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class InboxDispositionTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Inbox_row_states_are_per_user_and_sync_across_devices()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var rowKey = "n-" + Guid.NewGuid().ToString("N");

        using (var patch = await member.SendAsync(
                   HttpMethod.Patch,
                   "api/v1/me/inbox-states",
                   new { rowKey, archivedAt = DateTimeOffset.UtcNow },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        }

        var mine = await member.GetJsonAsync("api/v1/me/inbox-states");
        Assert.True(mine.TryGetProperty(rowKey, out var state));
        Assert.NotNull(state.GetProperty("archivedAt").GetString());

        var other = await admin.GetJsonAsync("api/v1/me/inbox-states");
        Assert.False(other.TryGetProperty(rowKey, out _));
    }

    [Fact]
    public async Task Remove_clears_a_row_disposition()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var rowKey = "a-test";

        using (var patch = await admin.SendAsync(
                   HttpMethod.Patch,
                   "api/v1/me/inbox-states",
                   new { rowKey, snoozeUntil = DateTimeOffset.UtcNow.AddDays(1) },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        }

        using (var clear = await admin.SendAsync(
                   HttpMethod.Patch,
                   "api/v1/me/inbox-states",
                   new { rowKey, remove = true },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        }

        var list = await admin.GetJsonAsync("api/v1/me/inbox-states");
        Assert.Equal(JsonValueKind.Object, list.ValueKind);
        Assert.False(list.TryGetProperty(rowKey, out _));
    }
}