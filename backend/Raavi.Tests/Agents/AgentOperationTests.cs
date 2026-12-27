using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class AgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Prepare_approve_commit_create_page_round_trip()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var prepare = await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageCreate,
            channel = AgentChannels.Mcp,
            clientId = "test",
            arguments = new { spaceKey = key, title = "From agent", parentId = (Guid?)null, publish = false },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();

        var pending = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(AgentOperationStatus.PendingApproval, pending.GetProperty("status").GetString());

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { note = "ok" });
        var commit = await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.True(commit.TryGetProperty("result", out var result) && result.TryGetProperty("pageId", out _));
    }
}