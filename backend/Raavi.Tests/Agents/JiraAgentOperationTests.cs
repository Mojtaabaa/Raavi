using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class JiraAgentOperationTests(SqlServerFixture fx)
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
                return (HttpStatusCode.Created, """{"id":"10001","key":"WIKI-42"}""");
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
                    return (HttpStatusCode.Created, """{"id":"9001"}""");
                }

                if (req.Method == "DELETE")
                {
                    return (HttpStatusCode.NoContent, "");
                }
            }

            if (path.Contains("/issue/WIKI-7", StringComparison.Ordinal) || path.Contains("/issue/10007", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"10007","key":"WIKI-7","fields":{"summary":"Existing","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"WIKI"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
            }

            if (path.Contains("/issue/10001", StringComparison.Ordinal) || path.Contains("/issue/WIKI-42", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"10001","key":"WIKI-42","fields":{"summary":"Agent issue","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"WIKI"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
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
            clientId = "jira-agent",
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
        var pageId = Id(await CreatePageAsync(admin, key, "Spec"));

        var createOp = await PrepareAsync(admin, AgentOperationTypes.JiraPageIssueCreate, new
        {
            pageId,
            connectorId,
            projectKey = "WIKI",
            issueTypeId = "10000",
            summary = "Agent issue",
            description = "Details",
        });
        var created = await CommitRoundTripAsync(admin, createOp);
        var linkId = created.GetProperty("result").GetProperty("linkId").GetGuid();
        Assert.Equal("WIKI-42", created.GetProperty("result").GetProperty("issueKey").GetString());

        var linkOp = await PrepareAsync(admin, AgentOperationTypes.JiraPageLink, new { pageId, connectorId, issueKeyOrId = "WIKI-7" });
        await CommitRoundTripAsync(admin, linkOp);
        Assert.Equal(2, (await admin.GetJsonAsync($"api/v1/pages/{pageId}/jira-links")).EnumerateArray().Count());

        var unlinkOp = await PrepareAsync(admin, AgentOperationTypes.JiraPageUnlink, new { pageId, linkId });
        await CommitRoundTripAsync(admin, unlinkOp);
        Assert.Single((await admin.GetJsonAsync($"api/v1/pages/{pageId}/jira-links")).EnumerateArray());
    }

    [Fact]
    public async Task Prepare_create_does_not_call_jira_issue_post()
    {
        SetupJiraTracker();
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var connectorId = await ConnectorIdAsync(admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = Id(await CreatePageAsync(admin, key, "No early create"));

        _ = await PrepareAsync(admin, AgentOperationTypes.JiraPageIssueCreate, new
        {
            pageId,
            connectorId,
            projectKey = "WIKI",
            issueTypeId = "10000",
            summary = "Later",
        });
        Assert.DoesNotContain(fx.Tracker.Received, r => r.Method == "POST" && r.Url.AbsolutePath.EndsWith("/rest/api/2/issue", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Duplicate_commit_is_idempotent()
    {
        SetupJiraTracker();
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var connectorId = await ConnectorIdAsync(admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = Id(await CreatePageAsync(admin, key, "Once"));
        var opId = await PrepareAsync(admin, AgentOperationTypes.JiraPageIssueCreate, new
        {
            pageId,
            connectorId,
            projectKey = "WIKI",
            issueTypeId = "10000",
            summary = "Once",
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var posts = fx.Tracker.Received.Count(r => r.Method == "POST" && r.Url.AbsolutePath.EndsWith("/rest/api/2/issue", StringComparison.Ordinal));
        Assert.Equal(1, posts);
    }
}