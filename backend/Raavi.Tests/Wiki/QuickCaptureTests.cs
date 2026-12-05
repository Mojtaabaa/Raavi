using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class QuickCaptureTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Captures_dedup_urls_and_list_mine_only()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);

        using (var first = await member.PostAsync("api/v1/me/captures", new { kind = "web", title = "A", body = "https://Example.com/page/" }))
        {
            Assert.True(first.IsSuccessStatusCode);
        }

        using (var dup = await member.PostAsync("api/v1/me/captures", new { kind = "web", title = "B", body = "https://example.com/page" }))
        {
            Assert.True(dup.IsSuccessStatusCode);
            var body = await ReadAsync(dup);
            Assert.True(body.GetProperty("merged").GetBoolean());
        }

        var mine = await member.GetJsonAsync("api/v1/me/captures");
        Assert.Equal(1, mine.GetArrayLength());

        var other = await admin.GetJsonAsync("api/v1/me/captures");
        Assert.Equal(0, other.GetArrayLength());
    }

    [Fact]
    public async Task Delete_removes_a_capture_row()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        using var created = await admin.PostAsync("api/v1/me/captures", new { kind = "note", title = "N", body = "text" });
        var id = (await ReadAsync(created)).GetProperty("item").GetProperty("id").GetGuid();

        using var del = await admin.SendAsync(HttpMethod.Delete, $"api/v1/me/captures/{id}", null, withXsrf: true);
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);

        var list = await admin.GetJsonAsync("api/v1/me/captures");
        Assert.Equal(0, list.GetArrayLength());
    }
}