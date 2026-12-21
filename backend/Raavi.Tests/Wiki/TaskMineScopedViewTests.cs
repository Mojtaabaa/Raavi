using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskMineScopedViewTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Scoped_task_view_lists_non_assigned_tasks_in_mine()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, viewerId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var spaceKey = await ViewOnlySpaceAsync(admin, adminId, viewerId);
        var category = await PostCategoryAsync(admin, new { name = "Reports" });
        var categoryId = category.GetProperty("id").GetGuid();

        var role = await CreateCustomRoleAsync(admin, "Task reader", [TaskPermissions.View]);
        await AssignCustomAsync(admin, viewerId, role.GetProperty("id").GetGuid(), "CategorySubtree", categoryId);

        using var created = await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new
        {
            title = "Quarterly review",
            primaryCategoryId = categoryId,
            assigneeId = adminId,
        });
        var taskId = (await ReadAsync(created)).GetProperty("id").GetGuid();

        var items = (await viewer.GetJsonAsync("api/v1/tasks/mine")).EnumerateArray();
        Assert.Contains(items, row => row.GetProperty("id").GetGuid() == taskId);
    }

    private static async Task<string> ViewOnlySpaceAsync(Browser admin, Guid adminId, Guid viewerId)
    {
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        var grants = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" }
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Append(new { subjectType = "User", subjectId = (Guid?)viewerId, action = "View", effect = "Allow" }).ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{key}/permissions", new { grants });
        await ReadAsync(put);
        return key;
    }

    private static async Task<JsonElement> PostCategoryAsync(Browser b, object body)
    {
        using var r = await b.PostAsync("api/v1/task-categories", body);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await ReadAsync(r);
    }

    private static async Task<JsonElement> CreateCustomRoleAsync(Browser admin, string name, string[] permissions)
    {
        using var r = await admin.PostAsync("api/v1/task-security/roles", new { name, permissions });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await ReadAsync(r);
    }

    private static async Task AssignCustomAsync(Browser admin, Guid userId, Guid customRoleId, string scope, Guid? categoryId)
    {
        using var r = await admin.PostAsync("api/v1/task-security/assignments", new
        {
            userId,
            roleKind = "Custom",
            customRoleId,
            scope,
            categoryId,
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }
}