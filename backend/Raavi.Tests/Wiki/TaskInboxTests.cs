using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Unified native + Jira list filters (Stage D5).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskInboxTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Inbox_merges_native_tasks_and_linked_jira_issues()
    {
        fx.Tracker.Reset();
        fx.Tracker.Respond = req =>
        {
            var path = req.Url.AbsolutePath;
            if (req.Method == "POST" && path.EndsWith("/rest/api/2/issue", StringComparison.Ordinal))
            {
                return (HttpStatusCode.Created, """{"id":"30001","key":"INBX-1"}""");
            }

            if (path.Contains("/remotelink", StringComparison.Ordinal))
            {
                return req.Method == "GET" ? (HttpStatusCode.OK, "[]") : (HttpStatusCode.Created, """{"id":"9010"}""");
            }

            if (path.Contains("/issue/30001", StringComparison.Ordinal) || path.Contains("/issue/INBX-1", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"30001","key":"INBX-1","fields":{"summary":"From Jira","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"INBX"},"assignee":null}}""");
            }

            if (path.EndsWith("/rest/api/2/project", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """[{"id":"1","key":"INBX","name":"Inbox"}]""");
            }

            return (HttpStatusCode.NotFound, "{}");
        };

        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "Jira", kind = "Jira", baseUrl = "https://jira.example.test", token = "t" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Native only" }));
        var linked = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Has Jira" }));
        var taskId = linked.GetProperty("id").GetGuid();
        await ReadAsync(await admin.PostAsync($"api/v1/tasks/{taskId}/jira-links", new { connectorId, issueKeyOrId = "INBX-1" }));

        var all = (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks/inbox?sourceKind=All")).EnumerateArray().ToList();
        Assert.Equal(3, all.Count);
        Assert.Contains(all, i => i.GetProperty("sourceKind").GetString() == "Native");
        Assert.Contains(all, i => i.GetProperty("sourceKind").GetString() == "Jira");

        var jiraOnly = (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks/inbox?sourceKind=Jira")).EnumerateArray().ToList();
        Assert.Single(jiraOnly);
        Assert.Equal("INBX-1", jiraOnly[0].GetProperty("external").GetProperty("issueKey").GetString());

        var nativeOnly = (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks/inbox?sourceKind=Native")).EnumerateArray().ToList();
        Assert.Equal(2, nativeOnly.Count);
        Assert.All(nativeOnly, i => Assert.Equal("Native", i.GetProperty("sourceKind").GetString()));
    }
}