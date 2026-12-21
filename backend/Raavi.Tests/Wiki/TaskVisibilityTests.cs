using System.Net;
using System.Text.Json;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskVisibilityTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Create_assigns_display_number()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        using var created = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Numbered" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await ReadAsync(created);
        Assert.Equal(1, body.GetProperty("number").GetInt32());
        Assert.Equal("TASK-1", body.GetProperty("displayNumber").GetString());
    }

    [Fact]
    public async Task Confidential_task_hidden_from_space_viewer()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (outsider, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceAsync(admin, adminId, (await outsider.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid());

        using var created = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Secret work", visibility = "Confidential" });
        var taskId = (await ReadAsync(created)).GetProperty("id").GetGuid();

        using var list = await outsider.GetAsync($"api/v1/spaces/{key}/tasks");
        var titles = (await ReadAsync(list)).EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToList();
        Assert.DoesNotContain("Secret work", titles);

        using var get = await outsider.GetAsync($"api/v1/tasks/{taskId:D}");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Assignee_can_see_confidential_task()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (assignee, _, assigneeId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceAsync(admin, adminId, assigneeId);

        using var created = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new
        {
            title = "For assignee only",
            visibility = "Confidential",
            assigneeId,
        });
        var taskId = (await ReadAsync(created)).GetProperty("id").GetGuid();

        using var get = await assignee.GetAsync($"api/v1/tasks/{taskId:D}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal("For assignee only", (await ReadAsync(get)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Analytics_excludes_confidential_tasks_for_outsider()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (outsider, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceAsync(admin, adminId, (await outsider.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid());

        await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Visible", visibility = "Organizational" });
        await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Hidden", visibility = "Confidential" });

        var summary = await outsider.GetJsonAsync($"api/v1/spaces/{key}/tasks/analytics");
        Assert.Equal(1, summary.GetProperty("openCount").GetInt32());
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
}