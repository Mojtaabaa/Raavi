using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class WikiPageMoveLabelAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Move_and_label_round_trip()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var parent = await CreatePageAsync(admin, key, "Parent");
        var child = await CreatePageAsync(admin, key, "Child", parent.GetProperty("id").GetGuid());
        var childId = child.GetProperty("id").GetGuid();

        var movePrepare = await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageMove,
            channel = AgentChannels.Mcp,
            arguments = new { pageId = childId, spaceKey = (string?)null, parentId = (Guid?)null, position = (int?)null },
        });
        var moveOp = movePrepare.GetProperty("operationId").GetGuid();
        await admin.PostOkAsync($"api/v1/agent-operations/{moveOp}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{moveOp}/commit", new { });

        var tree = await TreeTitlesAsync(admin, key);
        Assert.Contains("Child", tree);

        var labelPrepare = await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageLabelAdd,
            channel = AgentChannels.Mcp,
            arguments = new { pageId = childId, label = "agent-test" },
        });
        var labelOp = labelPrepare.GetProperty("operationId").GetGuid();
        await admin.PostOkAsync($"api/v1/agent-operations/{labelOp}/approve", new { });
        var commit = await admin.PostOkAsync($"api/v1/agent-operations/{labelOp}/commit", new { });
        Assert.Contains("agent-test", commit.GetProperty("result").GetProperty("labels").EnumerateArray().Select(l => l.GetString()!));
    }

    [Fact]
    public async Task Move_into_descendant_fails_at_prepare()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var parent = await CreatePageAsync(admin, key, "Root");
        var child = await CreatePageAsync(admin, key, "Kid", parent.GetProperty("id").GetGuid());
        var parentId = parent.GetProperty("id").GetGuid();
        var childId = child.GetProperty("id").GetGuid();

        using var response = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageMove,
            channel = AgentChannels.Mcp,
            arguments = new { pageId = parentId, parentId = childId },
        });
        Assert.False(response.IsSuccessStatusCode);
    }
}