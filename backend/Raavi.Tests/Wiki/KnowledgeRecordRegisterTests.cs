using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class KnowledgeRecordRegisterTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Decision_template_page_appears_in_register_and_respects_lifecycle_filter()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin);
        var key = space.GetProperty("key").GetString()!;
        var templates = await admin.GetJsonAsync($"api/v1/spaces/{key}/templates");
        var decisionTpl = templates.EnumerateArray().First(t => t.GetProperty("systemKey").GetString() == "decision-record");
        var tplId = decisionTpl.GetProperty("id").GetGuid();

        using var created = await admin.PostAsync($"api/v1/spaces/{key}/content", new
        {
            title = "ADR-001 Cache",
            contentType = "page",
            templateId = tplId,
            publish = true,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var pageId = Id(await ReadAsync(created));
        var gov = (await admin.GetJsonAsync($"api/v1/content/{pageId}")).GetProperty("governance");
        Assert.Equal("Decision", gov.GetProperty("recordKind").GetString());
        Assert.Equal("Draft", gov.GetProperty("lifecycleStatus").GetString());

        var all = await admin.GetJsonAsync("api/v1/knowledge-records?kind=Decision");
        Assert.Contains(all.EnumerateArray(), r => r.GetProperty("id").GetGuid() == pageId);

        var approvedOnly = await admin.GetJsonAsync("api/v1/knowledge-records?kind=Decision&lifecycleStatus=Approved");
        Assert.DoesNotContain(approvedOnly.EnumerateArray(), r => r.GetProperty("id").GetGuid() == pageId);

        using var put = await admin.PutAsync($"api/v1/content/{pageId}/governance", new { lifecycleStatus = "Approved" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        approvedOnly = await admin.GetJsonAsync("api/v1/knowledge-records?kind=Decision&lifecycleStatus=Approved");
        Assert.Contains(approvedOnly.EnumerateArray(), r => r.GetProperty("id").GetGuid() == pageId);
    }

    [Fact]
    public async Task Backfill_endpoint_is_idempotent_for_already_tagged_pages()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin);
        var key = space.GetProperty("key").GetString()!;
        var templates = await admin.GetJsonAsync($"api/v1/spaces/{key}/templates");
        var tplId = templates.EnumerateArray().First(t => t.GetProperty("systemKey").GetString() == "decision-record").GetProperty("id").GetGuid();

        using var created = await admin.PostAsync($"api/v1/spaces/{key}/content", new { title = "ADR idempotent", templateId = tplId, publish = true });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var first = await admin.PostAsync("api/v1/admin/knowledge-records/backfill", new { });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await admin.PostAsync("api/v1/admin/knowledge-records/backfill", new { });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var again = await ReadAsync(second);
        Assert.Equal(0, again.GetProperty("decisionTagged").GetInt32());
    }
}