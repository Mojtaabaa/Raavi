using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class SavedSearchTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Saved_searches_are_per_user_and_store_normalized_query()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);

        using (var put = await member.SendAsync(
                   HttpMethod.Put,
                   "api/v1/me/saved-searches",
                   new
                   {
                       name = "Ops deploy",
                       query = new
                       {
                           mode = "search",
                           q = "deploy checklist",
                           space = "ops",
                           tags = "runbook,ops",
                           tagMode = "all",
                           includeDescendants = true,
                           reviewDue = true,
                       },
                   },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        var mine = await member.GetJsonAsync("api/v1/me/saved-searches");
        Assert.Equal(JsonValueKind.Array, mine.ValueKind);
        Assert.Equal(1, mine.GetArrayLength());
        Assert.Equal("Ops deploy", mine[0].GetProperty("name").GetString());
        var id = mine[0].GetProperty("id").GetGuid();
        Assert.Equal("OPS", mine[0].GetProperty("query").GetProperty("space").GetString());
        Assert.Equal("deploy checklist", mine[0].GetProperty("query").GetProperty("q").GetString());

        var other = await admin.GetJsonAsync("api/v1/me/saved-searches");
        Assert.Equal(0, other.GetArrayLength());

        using var del = await member.SendAsync(HttpMethod.Delete, $"api/v1/me/saved-searches/{id}", null, withXsrf: true);
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
    }

    [Fact]
    public async Task Saved_search_rejects_empty_queries()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        using var put = await admin.SendAsync(
            HttpMethod.Put,
            "api/v1/me/saved-searches",
            new { name = "Empty", query = new { mode = "search", q = "" } },
            withXsrf: true);
        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
    }
}