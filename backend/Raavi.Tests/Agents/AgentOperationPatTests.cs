using System.Net;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class AgentOperationPatTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Pat_can_prepare_but_not_approve_or_reject()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "agent-pat-test");

        var prepare = await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageCreate,
            channel = AgentChannels.Mcp,
            clientId = "pat-test",
            arguments = new { spaceKey = key, title = "PAT page", parentId = (Guid?)null, publish = false },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();

        using var approve = await pat.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await Browser.AssertStatusAsync(approve, HttpStatusCode.Forbidden, "agent.approval_requires_session");

        using var reject = await pat.PostAsync($"api/v1/agent-operations/{opId}/reject", new { reason = "no" });
        await Browser.AssertStatusAsync(reject, HttpStatusCode.Forbidden, "agent.approval_requires_session");

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await pat.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });

        using var memberApprove = await member.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        Assert.Equal(HttpStatusCode.NotFound, memberApprove.StatusCode);
    }
}