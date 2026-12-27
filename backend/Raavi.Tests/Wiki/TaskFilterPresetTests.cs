using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskFilterPresetTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Task_filter_presets_are_per_user_and_merge_from_client()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        const string spaceKey = "DEMO";

        using (var put = await member.SendAsync(
                   HttpMethod.Put,
                   "api/v1/me/task-filter-presets",
                   new
                   {
                       name = "Board open",
                       spaceKey,
                       filter = "Open",
                       sourceKind = "Native",
                       layout = "board",
                       showArchived = false,
                   },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        var mine = await member.GetJsonAsync("api/v1/me/task-filter-presets");
        Assert.Equal(JsonValueKind.Array, mine.ValueKind);
        Assert.Equal(1, mine.GetArrayLength());
        Assert.Equal("Board open", mine[0].GetProperty("name").GetString());
        var id = mine[0].GetProperty("id").GetGuid();

        var other = await admin.GetJsonAsync("api/v1/me/task-filter-presets");
        Assert.Equal(0, other.GetArrayLength());

        using (var merge = await member.SendAsync(
                   HttpMethod.Put,
                   "api/v1/me/task-filter-presets/merge",
                   new
                   {
                       presets = new[]
                       {
                           new
                           {
                               id,
                               name = "Board open",
                               spaceKey,
                               filter = "All",
                               sourceKind = "All",
                               layout = "timeline",
                               showArchived = true,
                           },
                       },
                   },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, merge.StatusCode);
        }

        var updated = await member.GetJsonAsync("api/v1/me/task-filter-presets");
        Assert.Equal("All", updated[0].GetProperty("state").GetProperty("filter").GetString());
        Assert.True(updated[0].GetProperty("state").GetProperty("showArchived").GetBoolean());

        using var del = await member.SendAsync(HttpMethod.Delete, $"api/v1/me/task-filter-presets/{id}", null, withXsrf: true);
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
        var empty = await member.GetJsonAsync("api/v1/me/task-filter-presets");
        Assert.Equal(0, empty.GetArrayLength());
    }
}