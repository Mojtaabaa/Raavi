using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Task templates (Stage E3).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskTemplateTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Save_and_create_from_template_applies_checklists()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var created = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Onboarding" }));
        var taskId = created.GetProperty("id").GetGuid();
        var checklist = await ReadAsync(await admin.PostAsync($"api/v1/tasks/{taskId}/checklists", new { title = "Steps" }));
        var checklistId = checklist.GetProperty("id").GetGuid();
        await admin.PostAsync($"api/v1/task-checklists/{checklistId}/items", new { title = "Welcome pack", isRequired = true });

        var saved = await ReadAsync(await admin.PostAsync($"api/v1/tasks/{taskId}/save-as-template", new { name = "Onboard hire" }));
        var templateId = saved.GetProperty("id").GetGuid();

        var fromTpl = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks/from-template/{templateId}", new { title = "Alice hire" }));
        Assert.Equal("Alice hire", fromTpl.GetProperty("title").GetString());
        var newId = fromTpl.GetProperty("id").GetGuid();
        var lists = (await admin.GetJsonAsync($"api/v1/tasks/{newId}/checklists")).EnumerateArray().ToList();
        Assert.Single(lists);
        Assert.Equal(1, lists[0].GetProperty("items").GetArrayLength());
    }
}