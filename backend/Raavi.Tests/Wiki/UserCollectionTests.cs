using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class UserCollectionTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Collections_hold_pages_for_owner_only()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var page = Id(await CreatePageAsync(admin, key, "In collection"));

        using var create = await member.SendAsync(
            HttpMethod.Post,
            "api/v1/me/collections",
            new { name = "Reading list" },
            withXsrf: true);
        var colId = (await ReadAsync(create)).GetProperty("id").GetGuid();

        using (var add = await member.SendAsync(
                   HttpMethod.Post,
                   $"api/v1/me/collections/{colId}/items",
                   new { kind = "page", targetId = page },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        }

        var detail = await member.GetJsonAsync($"api/v1/me/collections/{colId}");
        Assert.Equal(1, detail.GetProperty("items").GetArrayLength());

        using var foreign = await admin.SendAsync(HttpMethod.Get, $"api/v1/me/collections/{colId}", null, withXsrf: true);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Shared_collection_is_read_only_for_grantee()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var page = Id(await CreatePageAsync(admin, key, "Shared page"));

        using var create = await admin.SendAsync(
            HttpMethod.Post,
            "api/v1/me/collections",
            new { name = "Team picks" },
            withXsrf: true);
        var colId = (await ReadAsync(create)).GetProperty("id").GetGuid();

        using (var add = await admin.SendAsync(
                   HttpMethod.Post,
                   $"api/v1/me/collections/{colId}/items",
                   new { kind = "page", targetId = page },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        }

        using (var shares = await admin.SendAsync(
                   HttpMethod.Put,
                   $"api/v1/me/collections/{colId}/shares",
                   new { userIds = new[] { memberId } },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, shares.StatusCode);
            var arr = (await ReadAsync(shares)).EnumerateArray().ToList();
            Assert.Single(arr);
            Assert.Equal("user", arr[0].GetProperty("subjectType").GetString());
            Assert.Equal(memberId, arr[0].GetProperty("subjectId").GetGuid());
        }

        var mine = await member.GetJsonAsync("api/v1/me/collections");
        Assert.Contains(mine.EnumerateArray(), e => e.GetProperty("id").GetGuid() == colId && e.GetProperty("sharedWithMe").GetBoolean());

        var detail = await member.GetJsonAsync($"api/v1/me/collections/{colId}");
        Assert.False(detail.GetProperty("canEdit").GetBoolean());
        Assert.Equal(1, detail.GetProperty("items").GetArrayLength());

        using var rename = await member.SendAsync(
            HttpMethod.Put,
            $"api/v1/me/collections/{colId}",
            new { name = "Hijack" },
            withXsrf: true);
        Assert.Equal(HttpStatusCode.NotFound, rename.StatusCode);
    }

    [Fact]
    public async Task Group_share_grants_read_only_access_to_members()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var page = Id(await CreatePageAsync(admin, key, "Group collection page"));

        var group = (await admin.PostOkAsync("api/v1/tenant/groups", new { name = $"grp-{UniqueKey()}" })).GetProperty("id").GetGuid();
        await admin.PostOkAsync($"api/v1/tenant/groups/{group}/members/{memberId}");

        using var create = await admin.SendAsync(HttpMethod.Post, "api/v1/me/collections", new { name = "Group list" }, withXsrf: true);
        var colId = (await ReadAsync(create)).GetProperty("id").GetGuid();

        await admin.PostOkAsync($"api/v1/me/collections/{colId}/items", new { kind = "page", targetId = page });

        using (var shares = await admin.SendAsync(
                   HttpMethod.Put,
                   $"api/v1/me/collections/{colId}/shares",
                   new { userIds = Array.Empty<Guid>(), groupIds = new[] { group } },
                   withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, shares.StatusCode);
            var arr = (await ReadAsync(shares)).EnumerateArray().ToList();
            Assert.Single(arr);
            Assert.Equal("group", arr[0].GetProperty("subjectType").GetString());
        }

        var detail = await member.GetJsonAsync($"api/v1/me/collections/{colId}");
        Assert.False(detail.GetProperty("canEdit").GetBoolean());
        Assert.Equal(1, detail.GetProperty("items").GetArrayLength());
    }
}