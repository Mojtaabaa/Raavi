using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class UserFavoritesTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<System.Text.Json.JsonElement> CreateBoardAsync(Browser b, string key, string title)
    {
        using var r = await b.PostAsync($"api/v1/spaces/{key}/whiteboards", new { title, elements = Array.Empty<object>() });
        return await ReadAsync(r);
    }

    [Fact]
    public async Task Me_favorites_lists_pages_and_whiteboards_together()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = UniqueKey();
        _ = await CreateSpaceAsync(admin, key);
        var pageId = Id(await CreatePageAsync(admin, key, "Hub page"));
        var boardId = Id(await CreateBoardAsync(admin, key, "Hub board"));

        using (var pageFav = await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/favorite", null, withXsrf: true))
        {
            Assert.Equal(HttpStatusCode.OK, pageFav.StatusCode);
        }

        using (var boardFav = await admin.PutAsync($"api/v1/whiteboards/{boardId}/favorite", new { }))
        {
            Assert.True(boardFav.IsSuccessStatusCode);
        }

        var hub = await admin.GetJsonAsync("api/v1/me/favorites");
        var pageIds = hub.GetProperty("pages").EnumerateArray().Select(Id).ToList();
        var boardIds = hub.GetProperty("whiteboards").EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(pageId, pageIds);
        Assert.Contains(boardId, boardIds);
    }
}