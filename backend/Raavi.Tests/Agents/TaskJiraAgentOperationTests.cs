using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class TaskJiraAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static Guid Id(JsonElement p) => p.GetProperty("id").GetGuid();

    private void SetupJiraTracker()
    {
        fx.Tracker.Reset();
        fx.Tracker.Respond = req =>
        {
            var path = req.Url.AbsolutePath;
            if (req.Method == "POST" && path.EndsWith("/rest/api/2/issue", StringComparison.Ordinal))
            {
                return (HttpStatusCode.Created, """{"id":"20001","key":"TASK-9"}""");
            }

            if (path.Contains("/issue/createmeta/", StringComparison.Ordinal) && path.Contains("issuetypes", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"issueTypes":[{"id":"10000","name":"Task","subtask":false}]}""");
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

                if (req.Method == "DELETE")
                {
                    return (HttpStatusCode.NoContent, "");
                }
            }

            if (path.Contains("/issue/TASK-8", StringComparison.Ordinal) || path.Contains("/issue/20008", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"20008","key":"TASK-8","fields":{"summary":"Existing task issue","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"TASK"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
            }

            if (path.Contains("/issue/20001", StringComparison.Ordinal) || path.Contains("/issue/TASK-9", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"20001","key":"TASK-9","fields":{"summary":"Agent task issue","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"TASK"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
            }

            return (HttpStatusCode.NotFound, "{}");
        };
    }

    private static async Task<Guid> ConnectorIdAsync(Browser admin)
    {
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "Jira DC", kind = "Jira", baseUrl = "https://jira.example.test", token = "jira-token" }))
        {
            await ReadAsync(c);
        }

        return (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
    }

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "jira-task-agent",
            arguments,
        })).GetProperty("operationId").GetGuid();

    private static async Task<JsonElement> CommitRoundTripAsync(Browser b, Guid opId)
    {
        await b.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        return await b.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
    }

    [Fact]
    public async Task Create_link_and_unlink_jira_issue_via_agent()
    {
        SetupJiraTracker();
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var connectorId = await ConnectorIdAsync(admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var taskId = Id(await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Agent task" })));

        var createOp = await PrepareAsync(admin, AgentOperationTypes.JiraTaskIssueCreate, new
        {
            taskId,
            connectorId,
            projectKey = "TASK",
            issueTypeId = "10000",
            summary = "Agent task issue",
            description = "Details",
        });
        var created = await CommitRoundTripAsync(admin, createOp);
        var linkId = created.GetProperty("result").GetProperty("linkId").GetGuid();
        Assert.Equal("TASK-9", created.GetProperty("result").GetProperty("issueKey").GetString());

        var linkOp = await PrepareAsync(admin, AgentOperationTypes.JiraTaskLink, new { taskId, connectorId, issueKeyOrId = "TASK-8" });
        await CommitRoundTripAsync(admin, linkOp);
        Assert.Equal(2, (await admin.GetJsonAsync($"api/v1/tasks/{taskId}/jira-links")).EnumerateArray().Count());

        var unlinkOp = await PrepareAsync(admin, AgentOperationTypes.JiraTaskUnlink, new { taskId, linkId });
        await CommitRoundTripAsync(admin, unlinkOp);
        Assert.Single((await admin.GetJsonAsync($"api/v1/tasks/{taskId}/jira-links")).EnumerateArray());
    }
}