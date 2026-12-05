using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class GovernanceAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static Guid Id(JsonElement p) => p.GetProperty("id").GetGuid();

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "governance-agent",
            arguments,
        })).GetProperty("operationId").GetGuid();

    private static async Task<JsonElement> CommitRoundTripAsync(Browser b, Guid opId)
    {
        await b.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        return await b.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
    }

    [Fact]
    public async Task Create_and_remove_relationship_via_agent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var a = await CreatePageAsync(admin, key, "Source");
        var b = await CreatePageAsync(admin, key, "Target");
        var aId = Id(a);
        var bId = Id(b);

        var createOp = await PrepareAsync(admin, AgentOperationTypes.ContentRelationshipCreate, new
        {
            sourceContentId = aId,
            targetContentId = bId,
            relationshipType = "References",
        });
        var committed = await CommitRoundTripAsync(admin, createOp);
        var relationshipId = committed.GetProperty("result").GetProperty("relationshipId").GetGuid();

        var links = await admin.GetJsonAsync($"api/v1/content/{aId}/relationships");
        Assert.Contains(links.EnumerateArray(), r => r.GetProperty("id").GetGuid() == relationshipId);

        var removeOp = await PrepareAsync(admin, AgentOperationTypes.ContentRelationshipRemove, new { sourceContentId = aId, relationshipId });
        await CommitRoundTripAsync(admin, removeOp);
        Assert.Empty((await admin.GetJsonAsync($"api/v1/content/{aId}/relationships")).EnumerateArray());
    }

    [Fact]
    public async Task Update_governance_classification_via_agent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Governed");
        var pageId = Id(page);

        var opId = await PrepareAsync(admin, AgentOperationTypes.ContentGovernanceUpdate, new
        {
            pageId,
            classification = "Confidential",
        });
        await CommitRoundTripAsync(admin, opId);

        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal("Confidential", loaded.GetProperty("governance").GetProperty("classification").GetString());
    }

    [Fact]
    public async Task Duplicate_commit_is_idempotent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var a = await CreatePageAsync(admin, key, "A");
        var b = await CreatePageAsync(admin, key, "B");
        var opId = await PrepareAsync(admin, AgentOperationTypes.ContentRelationshipCreate, new
        {
            sourceContentId = Id(a),
            targetContentId = Id(b),
            relationshipType = "RelatedTo",
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var status = (await admin.GetJsonAsync($"api/v1/agent-operations/{opId}")).GetProperty("status").GetString();
        Assert.Equal(AgentOperationStatus.Committed, status);
    }
}