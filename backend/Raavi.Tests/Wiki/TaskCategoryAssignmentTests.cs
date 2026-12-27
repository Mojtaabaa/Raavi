using System.Net;
using System.Text.Json;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskCategoryAssignmentTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Resolve_uses_direct_default_assignee_on_category()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, _, assigneeId) = await _kit.Identity.AddMemberAsync(tenant, admin);

        var space = await WikiTestKit.CreateSpaceAsync(admin, "TASKCAT");
        var spaceKey = space.GetProperty("key").GetString()!;
        var root = await PostCategoryAsync(admin, new { name = "Support" });
        var rootId = root.GetProperty("id").GetGuid();
        using var put = await admin.SendAsync(
            HttpMethod.Put,
            $"api/v1/task-categories/{rootId:D}",
            new
            {
                name = "Support",
                setDefaultAssignee = true,
                defaultAssigneeUserId = assigneeId,
            },
            withXsrf: true,
            ifMatch: $"\"r{root.GetProperty("revision").GetInt32()}\"");
        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);

        using var preview = await admin.PostAsync(
            "api/v1/task-categories/resolve-assignment",
            new { spaceKey, categoryId = rootId });
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var body = await ReadAsync(preview);
        Assert.Equal(assigneeId, body.GetProperty("assigneeUserId").GetGuid());
        Assert.Equal("CategoryDirect", body.GetProperty("assignmentSource").GetString());
    }

    [Fact]
    public async Task Resolve_uses_inherited_assignee_from_parent()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, _, assigneeId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var space = await WikiTestKit.CreateSpaceAsync(admin, "TCINH");
        var spaceKey = space.GetProperty("key").GetString()!;
        var parent = await PostCategoryAsync(admin, new { name = "Parent" });
        var parentId = parent.GetProperty("id").GetGuid();
        using var putParent = await admin.SendAsync(
            HttpMethod.Put,
            $"api/v1/task-categories/{parentId:D}",
            new { name = "Parent", setDefaultAssignee = true, defaultAssigneeUserId = assigneeId },
            withXsrf: true,
            ifMatch: $"\"r{parent.GetProperty("revision").GetInt32()}\"");
        Assert.Equal(HttpStatusCode.NoContent, putParent.StatusCode);
        var child = await PostCategoryAsync(admin, new { name = "Child", parentCategoryId = parentId });

        using var preview = await admin.PostAsync(
            "api/v1/task-categories/resolve-assignment",
            new { spaceKey, categoryId = child.GetProperty("id").GetGuid() });
        var body = await ReadAsync(preview);
        Assert.Equal(assigneeId, body.GetProperty("assigneeUserId").GetGuid());
        Assert.Equal("CategoryInherited", body.GetProperty("assignmentSource").GetString());
        Assert.True(body.GetProperty("inheritedFromParent").GetBoolean());
    }

    [Fact]
    public async Task Create_task_without_assignee_inherits_category_default()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, _, assigneeId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var space = await WikiTestKit.CreateSpaceAsync(admin, "TCASG");
        var spaceKey = space.GetProperty("key").GetString()!;
        var root = await PostCategoryAsync(admin, new { name = "Routing" });
        var rootId = root.GetProperty("id").GetGuid();
        var rev = root.GetProperty("revision").GetInt32();
        using var put = await admin.SendAsync(
            HttpMethod.Put,
            $"api/v1/task-categories/{rootId:D}",
            new { name = "Routing", setDefaultAssignee = true, defaultAssigneeUserId = assigneeId },
            withXsrf: true,
            ifMatch: $"\"r{rev}\"");
        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);

        using var create = await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new
        {
            title = "Routed task",
            primaryCategoryId = rootId,
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var task = await ReadAsync(create);
        Assert.Equal(assigneeId, task.GetProperty("assigneeId").GetGuid());
    }

    private static async Task<JsonElement> PostCategoryAsync(Browser b, object body)
    {
        using var r = await b.PostAsync("api/v1/task-categories", body);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await ReadAsync(r);
    }
}