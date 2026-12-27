using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskSecurityTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Category_manager_can_manage_subtree_not_sibling_root()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (manager, _, managerId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var rootA = await PostCategoryAsync(admin, new { name = "Dept A" });
        var rootAId = rootA.GetProperty("id").GetGuid();
        var rootB = await PostCategoryAsync(admin, new { name = "Dept B" });
        var rootBId = rootB.GetProperty("id").GetGuid();

        await AssignBuiltinAsync(admin, managerId, "category_manager", "CategorySubtree", rootAId);

        using var createChild = await manager.PostAsync("api/v1/task-categories", new { name = "Team", parentCategoryId = rootAId });
        Assert.Equal(HttpStatusCode.Created, createChild.StatusCode);

        using var deniedOtherRoot = await manager.PostAsync("api/v1/task-categories", new { name = "Intruder", parentCategoryId = rootBId });
        Assert.Equal(HttpStatusCode.Forbidden, deniedOtherRoot.StatusCode);
    }

    [Fact]
    public async Task Subtree_delete_grant_allows_delete_without_space_edit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, viewerId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var spaceKey = await ViewOnlySpaceAsync(admin, adminId, viewerId);
        var category = await PostCategoryAsync(admin, new { name = "Scoped" });
        var categoryId = category.GetProperty("id").GetGuid();

        var role = await CreateCustomRoleAsync(admin, "Deleter", [TaskPermissions.Delete]);
        await AssignCustomAsync(admin, viewerId, role.GetProperty("id").GetGuid(), "CategorySubtree", categoryId);

        using var created = await admin.PostAsync($"api/v1/spaces/{spaceKey}/tasks", new { title = "To remove", primaryCategoryId = categoryId });
        var taskId = (await ReadAsync(created)).GetProperty("id").GetGuid();

        using var deleted = await viewer.SendAsync(HttpMethod.Delete, $"api/v1/tasks/{taskId:D}", null, withXsrf: true);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var missing = await admin.GetAsync($"api/v1/tasks/{taskId:D}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Task_operator_can_create_in_category_without_space_edit_via_agent()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, viewerId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var spaceKey = await ViewOnlySpaceAsync(admin, adminId, viewerId);
        var category = await PostCategoryAsync(admin, new { name = "Ops" });
        var categoryId = category.GetProperty("id").GetGuid();
        await AssignBuiltinAsync(admin, viewerId, "task_operator", "CategorySubtree", categoryId);

        using var prep = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskCreate,
            channel = AgentChannels.Mcp,
            clientId = "rbac",
            arguments = new { spaceKey, title = "Scoped", primaryCategoryId = categoryId },
        });
        Assert.Equal(HttpStatusCode.OK, prep.StatusCode);
    }

    [Fact]
    public async Task Member_cannot_create_custom_task_role()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        using var denied = await member.PostAsync("api/v1/task-security/roles", new { name = "X", permissions = new[] { TaskPermissions.View } });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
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

    private static async Task AssignBuiltinAsync(Browser admin, Guid userId, string builtinKey, string scope, Guid? categoryId)
    {
        using var r = await admin.PostAsync("api/v1/task-security/assignments", new
        {
            userId,
            roleKind = "Builtin",
            builtinRoleKey = builtinKey,
            scope,
            categoryId,
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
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