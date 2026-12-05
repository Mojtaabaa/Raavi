using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class AgentOperationSecurityTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<Guid> PrepareCreatePageAsync(Browser browser, string spaceKey, string title = "Agent page")
    {
        var prepare = await browser.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageCreate,
            channel = AgentChannels.Mcp,
            clientId = "security-test",
            arguments = new { spaceKey, title, parentId = (Guid?)null, publish = false },
        });
        return prepare.GetProperty("operationId").GetGuid();
    }

    [Fact]
    public async Task Cross_user_get_returns_not_found()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareCreatePageAsync(admin, key);

        using var response = await member.GetAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Commit_without_approve_fails()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareCreatePageAsync(admin, key);

        using var response = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Reject_prevents_commit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareCreatePageAsync(admin, key);

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/reject", new { reason = "no" });
        using var response = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Double_commit_is_idempotent()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareCreatePageAsync(admin, key, "Once only");

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        var first = await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var pageId = first.GetProperty("result").GetProperty("pageId").GetGuid();
        var second = await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.Equal(pageId, second.GetProperty("result").GetProperty("pageId").GetGuid());
    }

    [Fact]
    public async Task Cancel_prevents_approve()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareCreatePageAsync(admin, key);

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/cancel", null);
        using var response = await admin.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        Assert.False(response.IsSuccessStatusCode);
    }
}