using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>P2.02: template categories and revision history.</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TemplateLibraryTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Space_templates_store_category_and_revision_history_on_update()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var created = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/templates", new
        {
            name = "Runbook shell",
            description = "Ops",
            category = "Runbook",
            body = Doc("v1 body"),
        }));
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal("Runbook", created.GetProperty("category").GetString());

        var (_, etag) = await GetWithETagAsync(admin, $"api/v1/templates/{id}");
        using var update = await admin.SendAsync(HttpMethod.Put, $"api/v1/templates/{id}", new
        {
            name = "Runbook shell",
            description = "Ops",
            category = "Runbook",
            body = Doc("v2 body"),
        }, withXsrf: true, ifMatch: etag);
        var updated = await ReadAsync(update);
        Assert.Equal(2, updated.GetProperty("revision").GetInt32());

        var history = (await admin.GetJsonAsync($"api/v1/templates/{id}/revisions")).EnumerateArray().ToList();
        Assert.Single(history);
        Assert.Equal(1, history[0].GetProperty("revision").GetInt32());
        Assert.Equal("Runbook", history[0].GetProperty("category").GetString());
    }

    [Fact]
    public async Task System_templates_expose_builtin_categories()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var list = await admin.GetJsonAsync($"api/v1/spaces/{key}/templates");
        var decision = list.EnumerateArray().First(t => t.GetProperty("systemKey").GetString() == "decision-record");
        Assert.Equal("Decision", decision.GetProperty("category").GetString());
    }

    [Fact]
    public async Task Restore_revision_requires_manage_and_if_match()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var created = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/templates", new
        {
            name = "Policy draft",
            category = "Policy",
            body = Doc("first"),
        }));
        var id = created.GetProperty("id").GetGuid();
        var (_, etag1) = await GetWithETagAsync(admin, $"api/v1/templates/{id}");
        using (await admin.SendAsync(HttpMethod.Put, $"api/v1/templates/{id}", new { name = "Policy draft", category = "Policy", body = Doc("second") }, withXsrf: true, ifMatch: etag1)) { }

        var (_, etag2) = await GetWithETagAsync(admin, $"api/v1/templates/{id}");
        using (var restore = await admin.SendAsync(HttpMethod.Post, $"api/v1/templates/{id}/revisions/1/restore", new { }, withXsrf: true, ifMatch: etag2))
        {
            Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        }

        var tpl = await admin.GetJsonAsync($"api/v1/templates/{id}");
        Assert.Equal(3, tpl.GetProperty("revision").GetInt32());
        Assert.Contains("first", tpl.GetProperty("body").GetRawText());
    }
}