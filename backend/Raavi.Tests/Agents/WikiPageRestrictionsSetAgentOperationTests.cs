using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class WikiPageRestrictionsSetAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Restrictions_prepare_commit_clears_lists()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Restricted", body: Doc("x"))).GetProperty("id").GetGuid();

        var prepare = await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageRestrictionsSet,
            channel = AgentChannels.Mcp,
            clientId = "restrictions-agent-test",
            arguments = new { pageId, view = Array.Empty<object>(), edit = Array.Empty<object>() },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });

        var restrictions = await admin.GetJsonAsync($"api/v1/content/{pageId}/restrictions");
        Assert.Empty(restrictions.GetProperty("view").EnumerateArray());
        Assert.Empty(restrictions.GetProperty("edit").EnumerateArray());
    }
}