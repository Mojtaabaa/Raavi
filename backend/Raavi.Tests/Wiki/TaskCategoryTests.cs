using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Identity;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskCategoryTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Tenant_admin_can_create_tree_and_member_can_read()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);

        var root = await CreateCategoryAsync(admin, new { name = "Technical Department" });
        var rootId = root.GetProperty("id").GetGuid();
        var child = await CreateCategoryAsync(admin, new { name = "Backend", parentCategoryId = rootId });
        Assert.Equal(rootId, child.GetProperty("parentCategoryId").GetGuid());

        var tree = await member.GetJsonAsync("api/v1/task-categories/tree");
        Assert.Equal(1, tree.GetArrayLength());
        Assert.Equal("Technical Department", tree[0].GetProperty("name").GetString());
        Assert.Equal(1, tree[0].GetProperty("children").GetArrayLength());
        Assert.Equal("Backend", tree[0].GetProperty("children")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Member_cannot_create_category()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        using var r = await member.PostAsync("api/v1/task-categories", new { name = "Forbidden" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Duplicate_sibling_name_rejected()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        await CreateCategoryAsync(admin, new { name = "Support" });
        using var dup = await admin.PostAsync("api/v1/task-categories", new { name = "support" });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Move_under_descendant_rejected()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var root = await CreateCategoryAsync(admin, new { name = "Root" });
        var rootId = root.GetProperty("id").GetGuid();
        var revRoot = root.GetProperty("revision").GetInt32();
        var child = await CreateCategoryAsync(admin, new { name = "Child", parentCategoryId = rootId });
        var childId = child.GetProperty("id").GetGuid();
        using var move = await admin.SendAsync(
            HttpMethod.Post,
            $"api/v1/task-categories/{rootId}/move",
            new { parentCategoryId = childId },
            withXsrf: true,
            ifMatch: $"\"r{revRoot}\"");
        Assert.Equal(HttpStatusCode.BadRequest, move.StatusCode);
    }

    [Fact]
    public async Task Reorder_siblings_via_move_insert_index()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var a = await CreateCategoryAsync(admin, new { name = "A", sortOrder = 0 });
        var b = await CreateCategoryAsync(admin, new { name = "B", sortOrder = 10 });
        var c = await CreateCategoryAsync(admin, new { name = "C", sortOrder = 20 });
        var cId = c.GetProperty("id").GetGuid();
        var rev = c.GetProperty("revision").GetInt32();

        using var move = await admin.SendAsync(
            HttpMethod.Post,
            $"api/v1/task-categories/{cId}/move",
            new { parentCategoryId = (Guid?)null, insertIndex = 0 },
            withXsrf: true,
            ifMatch: $"\"r{rev}\"");
        Assert.Equal(HttpStatusCode.NoContent, move.StatusCode);

        var tree = await admin.GetJsonAsync("api/v1/task-categories/tree");
        Assert.Equal(3, tree.GetArrayLength());
        Assert.Equal("C", tree[0].GetProperty("name").GetString());
        Assert.Equal("A", tree[1].GetProperty("name").GetString());
        Assert.Equal("B", tree[2].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Archive_category_with_tasks_rejected()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin, "CATUSE");
        var spaceKey = space.GetProperty("key").GetString()!;
        var cat = await CreateCategoryAsync(admin, new { name = "In use" });
        var catId = cat.GetProperty("id").GetGuid();
        using (await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "T1", primaryCategoryId = catId }))
        {
        }

        using var archive = await admin.SendAsync(
            HttpMethod.Post,
            $"api/v1/task-categories/{catId}/archive",
            new { },
            withXsrf: true,
            ifMatch: $"\"r{cat.GetProperty("revision").GetInt32()}\"");
        Assert.Equal(HttpStatusCode.Conflict, archive.StatusCode);

        var tree = await admin.GetJsonAsync("api/v1/task-categories/tree");
        Assert.True(tree[0].GetProperty("subtreeHasTasks").GetBoolean());
    }

    private static async Task<JsonElement> CreateCategoryAsync(Browser b, object body)
    {
        using var r = await b.PostAsync("api/v1/task-categories", body);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await ReadAsync(r);
    }
}