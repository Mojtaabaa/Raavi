using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Task↔Jira linking (Stage D4).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskIssueLinkTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Create_and_link_jira_issue_from_task()
    {
        fx.Tracker.Reset();
        fx.Tracker.Respond = req =>
        {
            var path = req.Url.AbsolutePath;
            if (req.Method == "POST" && path.EndsWith("/rest/api/2/issue", StringComparison.Ordinal))
            {
                return (HttpStatusCode.Created, """{"id":"20001","key":"TASK-7"}""");
            }

            if (path.Contains("/remotelink", StringComparison.Ordinal))
            {
                if (req.Method == "GET")
                {
                    return (HttpStatusCode.OK, "[]");
                }

                if (req.Method is "POST" or "PUT")
                {
                    return (HttpStatusCode.Created, """{"id":"9002"}""");
                }
            }

            if (path.Contains("/issue/20001", StringComparison.Ordinal) || path.Contains("/issue/TASK-7", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"20001","key":"TASK-7","fields":{"summary":"Ship it","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"TASK"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
            }

            if (path.EndsWith("/rest/api/2/project", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """[{"id":"10000","key":"TASK","name":"Tasks"}]""");
            }

            return (HttpStatusCode.NotFound, "{}");
        };

        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "Jira DC", kind = "Jira", baseUrl = "https://jira.example.test", token = "jira-token" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Ship it" }));
        var taskId = task.GetProperty("id").GetGuid();

        var created = await ReadAsync(await admin.PostAsync($"api/v1/tasks/{taskId}/jira-links/create", new
        {
            connectorId,
            projectKey = "TASK",
            issueTypeId = "10000",
            summary = "Ship it",
            description = "Details",
        }));

        Assert.Equal("TASK-7", created.GetProperty("issueKey").GetString());
        Assert.Equal(taskId, created.GetProperty("taskId").GetGuid());
        var linkId = created.GetProperty("id").GetGuid();
        Assert.Single((await admin.GetJsonAsync($"api/v1/tasks/{taskId}/jira-links")).EnumerateArray());

        var linked = await ReadAsync(await admin.PostAsync($"api/v1/tasks/{taskId}/jira-links", new { connectorId, issueKeyOrId = "TASK-7" }));
        Assert.Equal(linkId, linked.GetProperty("id").GetGuid());

        using (var del = await admin.DeleteAsync($"api/v1/tasks/{taskId}/jira-links/{linkId}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
        }

        Assert.Empty((await admin.GetJsonAsync($"api/v1/tasks/{taskId}/jira-links")).EnumerateArray());
    }
}