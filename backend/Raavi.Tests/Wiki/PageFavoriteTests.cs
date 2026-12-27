using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class PageFavoriteTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Favorite_pages_are_per_user_and_listed_for_viewable_content_only()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var page = Id(await CreatePageAsync(admin, key, "Star me"));

        using (var put = await member.SendAsync(HttpMethod.Put, $"api/v1/content/{page}/favorite", null, withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            var body = await ReadAsync(put);
            Assert.True(body.GetProperty("favorited").GetBoolean());
        }

        var mine = await member.GetJsonAsync("api/v1/me/favorite-pages");
        Assert.Contains(mine.EnumerateArray(), e => Id(e) == page);

        var other = await admin.GetJsonAsync("api/v1/me/favorite-pages");
        Assert.DoesNotContain(other.EnumerateArray(), e => Id(e) == page);

        using (var del = await member.SendAsync(HttpMethod.Delete, $"api/v1/content/{page}/favorite", null, withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, del.StatusCode);
        }

        var after = await member.GetJsonAsync("api/v1/me/favorite-pages");
        Assert.DoesNotContain(after.EnumerateArray(), e => Id(e) == page);
    }

    [Fact]
    public async Task Merge_uploads_client_favorite_ids_once_per_call()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var a = Id(await CreatePageAsync(admin, key, "Merge A"));
        var b = Id(await CreatePageAsync(admin, key, "Merge B"));

        using var merge = await admin.SendAsync(
            HttpMethod.Put,
            "api/v1/me/favorite-pages/merge",
            new { contentIds = new[] { a, b } },
            withXsrf: true);
        Assert.Equal(HttpStatusCode.OK, merge.StatusCode);
        var merged = await ReadAsync(merge);
        Assert.Equal(2, merged.GetProperty("merged").GetInt32());

        var list = await admin.GetJsonAsync("api/v1/me/favorite-pages");
        Assert.Equal(2, list.GetArrayLength());
    }
}