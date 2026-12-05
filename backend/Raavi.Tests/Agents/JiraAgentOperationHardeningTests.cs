using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Agents.Persistence;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class JiraAgentOperationHardeningTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static Guid Id(JsonElement p) => p.GetProperty("id").GetGuid();

    private void SetupJiraTracker() => fx.Tracker.Respond = req =>
    {
        var path = req.Url.AbsolutePath;
        if (path.Contains("/issue/createmeta/", StringComparison.Ordinal))
        {
            return (HttpStatusCode.OK, """{"issueTypes":[{"id":"10000","name":"Task"}]}""");
        }

        if (path.Contains("/issue/", StringComparison.Ordinal))
        {
            return (HttpStatusCode.OK, """{"id":"10001","key":"WIKI-7","fields":{"summary":"X","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"WIKI"}}}""");
        }

        return (HttpStatusCode.NotFound, "{}");
    };

    private static async Task<string> ViewOnlySpaceForViewerAsync(Browser admin, Guid adminId, Guid viewerId)
    {
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        var grants = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" }
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Append(new { subjectType = "User", subjectId = (Guid?)viewerId, action = "View", effect = "Allow" }).ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{key}/permissions", new { grants });
        await ReadAsync(put);
        return key;
    }

    private async Task BackdateExpiryAsync(IdentityTestKit.TestTenant tenant, Guid opId)
    {
        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var db = scope.ServiceProvider.GetRequiredService<AgentsDbContext>();
        await db.Operations.Where(o => o.Id == opId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.ExpiresAt, _ => DateTimeOffset.UtcNow.AddHours(-1)));
    }

    [Fact]
    public async Task Viewer_cannot_prepare_jira_link()
    {
        SetupJiraTracker();
        fx.Tracker.Reset();
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var viewerId = (await viewer.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceForViewerAsync(admin, adminId, viewerId);
        var pageId = Id(await CreatePageAsync(admin, key, "Locked"));
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "J", kind = "Jira", baseUrl = "https://jira.example.test", token = "t" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        using var prepare = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.JiraPageLink,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { pageId, connectorId, issueKeyOrId = "WIKI-7" },
        });
        Assert.False(prepare.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Cross_tenant_prepare_fails()
    {
        SetupJiraTracker();
        var (_, adminA, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, adminB, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(adminA)).GetProperty("key").GetString()!;
        var pageId = Id(await CreatePageAsync(adminA, key, "A"));
        using (var c = await adminA.PostAsync("api/v1/integrations/connectors", new { name = "J", kind = "Jira", baseUrl = "https://jira.example.test", token = "t" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await adminA.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        using var prepare = await adminB.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.JiraPageLink,
            channel = AgentChannels.Mcp,
            clientId = "x",
            arguments = new { pageId, connectorId, issueKeyOrId = "WIKI-7" },
        });
        Assert.False(prepare.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Pat_cannot_approve_jira_operation()
    {
        SetupJiraTracker();
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "jira-pat");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = Id(await CreatePageAsync(admin, key, "P"));
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "J", kind = "Jira", baseUrl = "https://jira.example.test", token = "t" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        var prepare = await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.JiraPageLink,
            channel = AgentChannels.Mcp,
            clientId = "pat",
            arguments = new { pageId, connectorId, issueKeyOrId = "WIKI-7" },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();
        using var approve = await pat.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await Browser.AssertStatusAsync(approve, HttpStatusCode.Forbidden, "agent.approval_requires_session");
    }

    [Fact]
    public async Task Expired_approval_blocks_commit()
    {
        SetupJiraTracker();
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = Id(await CreatePageAsync(admin, key, "E"));
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "J", kind = "Jira", baseUrl = "https://jira.example.test", token = "t" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        var opId = (await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.JiraPageLink,
            channel = AgentChannels.Mcp,
            clientId = "exp",
            arguments = new { pageId, connectorId, issueKeyOrId = "WIKI-7" },
        })).GetProperty("operationId").GetGuid();
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await BackdateExpiryAsync(tenant, opId);
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Conflict, "agent.expired");
    }
}