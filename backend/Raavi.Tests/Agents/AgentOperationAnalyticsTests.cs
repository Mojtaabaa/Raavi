using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class AgentOperationAnalyticsTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Admin_summary_returns_aggregates_member_is_forbidden()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var spaceKey = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageCreate,
            channel = AgentChannels.Mcp,
            clientId = "analytics-test",
            arguments = new { spaceKey, title = "MCP analytics", parentId = (Guid?)null, publish = false },
        });

        using (var denied = await member.GetAsync("api/v1/admin/agent-operations/summary?days=7"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        var summary = await admin.GetJsonAsync("api/v1/admin/agent-operations/summary?days=7");
        Assert.True(summary.GetProperty("totalOperations").GetInt32() >= 1);
        Assert.True(summary.GetProperty("byStatus").GetProperty(AgentOperationStatus.PendingApproval).GetInt32() >= 1);
        Assert.True(summary.GetProperty("byChannel").GetProperty(AgentChannels.Mcp).GetInt32() >= 1);
        Assert.Contains(
            summary.GetProperty("byOperationType").EnumerateArray(),
            row => row.GetProperty("operationType").GetString() == AgentOperationTypes.WikiPageCreate);
    }
}