using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Task AI — draft, extract, risks, assist (Stage F).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskAiTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private const string Url = "https://ai.example.test/v1";

    private static object Settings(string key, bool enabled = true, int cap = 0) =>
        new { enabled, baseUrl = Url, model = "wiki-model", apiKey = key, monthlyTokenCap = cap, maxOutputTokens = 400 };

    private async Task<(Browser Admin, string Key, string SpaceKey)> TenantWithAiAsync()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var apiKey = "sk-" + Guid.NewGuid().ToString("N");
        using (var r = await admin.PutAsync("api/v1/ai/settings", Settings(apiKey)))
        {
            await ReadAsync(r);
        }

        var space = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        return (admin, apiKey, space);
    }

    [Fact]
    public async Task Risks_list_overdue_and_missing_responsible_without_calling_the_model()
    {
        var (admin, _, key) = await TenantWithAiAsync();
        fx.Ai.Reset();
        using (var overdue = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Late item", dueDate = "2020-01-01" }))
        {
            await ReadAsync(overdue);
        }

        using (var bare = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Unowned" }))
        {
            await ReadAsync(bare);
        }

        var risks = (await admin.GetJsonAsync($"api/v1/ai/tasks/risks?spaceKey={key}")).EnumerateArray().ToArray();
        Assert.Contains(risks, r => r.GetProperty("code").GetString() == "overdue" && r.GetProperty("title").GetString() == "Late item");
        Assert.Contains(risks, r => r.GetProperty("code").GetString() == "no_responsible" && r.GetProperty("title").GetString() == "Unowned");
        Assert.Empty(fx.Ai.Calls);
    }

    [Fact]
    public async Task Draft_returns_parsed_fields_from_model_json()
    {
        fx.Ai.Reset();
        var (admin, apiKey, key) = await TenantWithAiAsync();
        fx.Ai.Reply = """{"title":"Fix pump","notes":"Check valve","priority":"High","dueDate":null,"assigneeName":null}""";

        using var r = await admin.PostAsync("api/v1/ai/tasks/draft", new { spaceKey = key, prompt = "Urgent pump repair" });
        var body = await ReadAsync(r);
        Assert.Equal("Fix pump", body.GetProperty("draft").GetProperty("title").GetString());
        Assert.Equal("High", body.GetProperty("draft").GetProperty("priority").GetString());
        Assert.Equal("wiki-model", body.GetProperty("model").GetString());
        Assert.Single(fx.Ai.Calls, c => c.Authorization == $"Bearer {apiKey}");
        Assert.Equal("task_draft", (await admin.GetJsonAsync("api/v1/ai/usage")).GetProperty("byFeature").EnumerateArray().Last().GetProperty("feature").GetString());
    }

    [Fact]
    public async Task Page_extract_creates_task_only_when_confirmed()
    {
        fx.Ai.Reset();
        var (admin, _, key) = await TenantWithAiAsync();
        var page = Id(await CreatePageAsync(admin, key, "Retro notes", body: Doc("Action: Bob will ship the release notes by Friday.")));
        fx.Ai.Reply = """{"title":"Ship release notes","notes":"Before Friday","priority":"Normal","dueDate":"2026-12-01","assigneeName":null,"sourceCitation":"ship the release notes"}""";

        using (var preview = await admin.PostAsync($"api/v1/ai/pages/{page}/tasks/extract", new { confirmed = false }))
        {
            var p = await ReadAsync(preview);
            Assert.Equal("Ship release notes", p.GetProperty("draft").GetProperty("title").GetString());
            Assert.Equal(JsonValueKind.Null, p.GetProperty("createdTaskId").ValueKind);
        }

        var before = (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks")).GetArrayLength();
        using (var ok = await admin.PostAsync($"api/v1/ai/pages/{page}/tasks/extract", new { confirmed = true }))
        {
            var created = await ReadAsync(ok);
            Assert.NotEqual(JsonValueKind.Null, created.GetProperty("createdTaskId").ValueKind);
        }

        Assert.Equal(before + 1, (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks")).GetArrayLength());
    }

    [Fact]
    public async Task Assist_answers_from_visible_tasks()
    {
        fx.Ai.Reset();
        var (admin, _, key) = await TenantWithAiAsync();
        using (var t = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Deploy staging", priority = "High" }))
        {
            await ReadAsync(t);
        }

        fx.Ai.Reply = "Deploy staging is High priority [T1].";
        using var r = await admin.PostAsync("api/v1/ai/tasks/assist", new { spaceKey = key, question = "What is urgent?" });
        var body = await ReadAsync(r);
        Assert.Contains("Deploy staging", body.GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.NotEmpty(body.GetProperty("sources").EnumerateArray());
    }

    [Fact]
    public async Task Recommend_assignees_returns_workload_candidates()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var open = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Needs owner", assigneeId = memberId }));
        var taskId = open.GetProperty("id").GetGuid();

        using (var other = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Busy work", assigneeId = memberId }))
        {
            await ReadAsync(other);
        }

        var recs = (await admin.GetJsonAsync($"api/v1/ai/tasks/{taskId}/recommend-assignees")).EnumerateArray().ToArray();
        Assert.Contains(recs, r => r.GetProperty("userId").GetGuid() == memberId);
        Assert.All(recs, r => Assert.True(r.GetProperty("openTaskCount").GetInt32() >= 0));
    }
}