using System.Net;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class WikiPagePublishAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Publish_prepare_commit_round_trip()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Go live", body: Doc("published"))).GetProperty("id").GetGuid();
        var (_, draftEtag) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}/draft");
        using (var saveDraft = await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/draft", new { title = "Go live", body = Doc("content") }, withXsrf: true, ifMatch: draftEtag))
        {
            Assert.Equal(HttpStatusCode.OK, saveDraft.StatusCode);
        }

        var prepare = await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPagePublish,
            channel = AgentChannels.Mcp,
            clientId = "publish-agent-test",
            arguments = new { pageId, changeSummary = "Agent publish" },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });

        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal(2, loaded.GetProperty("version").GetInt32());
    }
}