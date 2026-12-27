using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskQuickFindTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Quick_find_returns_tasks_by_title_and_display_number()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        using (await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Deploy release train" })) { }
        var created = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "UniqueZebraTask" }));
        var num = created.GetProperty("displayNumber").GetString();

        var byTitle = await admin.GetJsonAsync("api/v1/quick-find?q=Zebra&limit=10");
        Assert.Contains(byTitle.GetProperty("tasks").EnumerateArray(), t => t.GetProperty("title").GetString() == "UniqueZebraTask");

        var byNum = await admin.GetJsonAsync($"api/v1/quick-find?q={num}&limit=10");
        Assert.Contains(byNum.GetProperty("tasks").EnumerateArray(), t => t.GetProperty("displayNumber").GetString() == num);
    }

    [Fact]
    public async Task Quick_find_matches_notes_and_returns_category_path()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin, "QFCAT")).GetProperty("key").GetString()!;
        using var root = await admin.PostAsync("api/v1/task-categories", new { name = "QuickRoot" });
        var rootId = (await ReadAsync(root)).GetProperty("id").GetGuid();
        using (await admin.PostAsync($"api/v1/spaces/{key}/tasks", new
        {
            title = "Surface title",
            notes = "SecretGopherNoteToken",
            primaryCategoryId = rootId,
        }))
        {
        }

        var hits = await admin.GetJsonAsync("api/v1/quick-find?q=GopherNote&limit=10");
        var row = hits.GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("title").GetString() == "Surface title");
        Assert.Equal("TASK-", row.GetProperty("displayNumber").GetString()![..5], StringComparer.OrdinalIgnoreCase);
        var path = row.GetProperty("categoryPath").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(new[] { "QuickRoot" }, path!);
    }
}