using System.Net;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class WikiPageExtendedAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments)
    {
        var prepare = await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "wiki-ext-agent-test",
            arguments,
        });
        return prepare.GetProperty("operationId").GetGuid();
    }

    private static async Task CommitRoundTripAsync(Browser b, Guid opId)
    {
        await b.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await b.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
    }

    [Fact]
    public async Task Custom_fields_prepare_commit_round_trip()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Fields page")).GetProperty("id").GetGuid();

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var putSchema = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new object[] { new { name = "Owner", type = "Text" } },
        }, withXsrf: true, ifMatch: schemaEtag);
        var schema = await ReadAsync(putSchema);
        var ownerId = schema.GetProperty("fields")[0].GetProperty("id").GetString()!;

        var opId = await PrepareAsync(admin, AgentOperationTypes.WikiPageCustomFieldsSet, new
        {
            pageId,
            values = new Dictionary<string, string> { [ownerId] = "Platform team" },
        });
        var preview = (await admin.GetJsonAsync($"api/v1/agent-operations/{opId}")).GetProperty("preview");
        Assert.True(preview.GetProperty("changes").EnumerateObject().Any());

        await CommitRoundTripAsync(admin, opId);
        var values = await admin.GetJsonAsync($"api/v1/content/{pageId}/custom-fields");
        Assert.Equal("Platform team", values.GetProperty("values").GetProperty(ownerId).GetString());
    }

    [Fact]
    public async Task Append_prepare_commit_round_trip()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Notes", body: Doc("start"))).GetProperty("id").GetGuid();

        var opId = await PrepareAsync(admin, AgentOperationTypes.WikiPageAppend, new { pageId, text = "Added via agent" });
        await CommitRoundTripAsync(admin, opId);
        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Contains("Added via agent", loaded.ToString());
    }

    [Fact]
    public async Task Page_comment_prepare_commit_round_trip()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Discuss")).GetProperty("id").GetGuid();

        var opId = await PrepareAsync(admin, AgentOperationTypes.WikiPageCommentAdd, new { pageId, text = "MCP review comment" });
        var preview = (await admin.GetJsonAsync($"api/v1/agent-operations/{opId}")).GetProperty("preview");
        Assert.Equal("MCP review comment", preview.GetProperty("commentPlainText").GetString());

        await CommitRoundTripAsync(admin, opId);
        var comments = await admin.GetJsonAsync($"api/v1/content/{pageId}/comments");
        Assert.Contains("MCP review comment", comments.ToString());
    }
}