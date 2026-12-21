using System.Net;
using System.Text.Json;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskCategoryFilterTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task List_tasks_by_category_includes_subtree()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin, "CATFIL");
        var spaceKey = space.GetProperty("key").GetString()!;
        var root = await PostCategoryAsync(admin, new { name = "Root" });
        var rootId = root.GetProperty("id").GetGuid();
        var child = await PostCategoryAsync(admin, new { name = "Child", parentCategoryId = rootId });

        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "On root", primaryCategoryId = rootId }))
        {
        }

        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "On child", primaryCategoryId = child.GetProperty("id").GetGuid() }))
        {
        }

        using var uncategorized = await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "No category" });
        Assert.Equal(HttpStatusCode.Created, uncategorized.StatusCode);

        var filtered = await admin.GetJsonAsync($"api/v1/spaces/{spaceKey}/tasks?category={rootId}");
        var titles = filtered.EnumerateArray().Select(t => t.GetProperty("title").GetString()).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { "On child", "On root" }, titles);
        foreach (var row in filtered.EnumerateArray())
        {
            Assert.True(row.GetProperty("categoryPath").GetArrayLength() >= 1);
        }
    }

    [Fact]
    public async Task Wiki_search_task_hits_respect_category_subtree()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin, "WKCAT");
        var spaceKey = space.GetProperty("key").GetString()!;
        var root = await PostCategoryAsync(admin, new { name = "WikiRoot" });
        var rootId = root.GetProperty("id").GetGuid();
        var child = await PostCategoryAsync(admin, new { name = "WikiChild", parentCategoryId = rootId });

        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "Wiki task root", primaryCategoryId = rootId }))
        {
        }

        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "Wiki task child", primaryCategoryId = child.GetProperty("id").GetGuid() }))
        {
        }

        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "Wiki task none" }))
        {
        }

        var search = await admin.GetJsonAsync($"api/v1/search?spaces={spaceKey}&taskCategory={rootId}&q=Wiki");
        var taskTitles = search.GetProperty("tasks").EnumerateArray()
            .Select(t => t.GetProperty("title").GetString())
            .OrderBy(x => x)
            .ToArray();
        Assert.Equal(new[] { "Wiki task child", "Wiki task root" }, taskTitles);
    }

    private static async Task<JsonElement> PostCategoryAsync(Browser b, object body)
    {
        using var r = await b.PostAsync("api/v1/task-categories", body);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await ReadAsync(r);
    }
}