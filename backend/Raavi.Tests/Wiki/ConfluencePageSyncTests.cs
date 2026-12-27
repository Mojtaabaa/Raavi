using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Migration.Confluence;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Migration;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class ConfluencePageSyncTests(SqlServerFixture fx)
{
    private const string Token = "tok-very-secret-123";
    private const string Url = "https://wiki.example.test/confluence";
    private readonly IdentityTestKit _identity = new(fx);

    private async Task RunJobAsync(IdentityTestKit.TestTenant tenant, Guid jobId)
    {
        var scope = fx.Api.Services.GetRequiredService<ITenantScopeFactory>().CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        await using (scope.ConfigureAwait(false))
        {
            var job = ActivatorUtilities.GetServiceOrCreateInstance<ConfluenceMigrationJob>(scope.ServiceProvider);
            await job.ExecuteAsync(new MigrationJobArgs(jobId), CancellationToken.None);
        }
    }

    private static async Task<JsonElement> RunMigrationAsync(ConfluencePageSyncTests t, IdentityTestKit.TestTenant tenant, Browser admin)
    {
        using var created = await admin.PostAsync("api/v1/migrations/confluence", new { url = Url, token = Token, dryRun = false });
        var id = Id(await ReadAsync(created));
        using var start = await admin.PostAsync($"api/v1/migrations/confluence/{id}/start");
        Assert.True(start.IsSuccessStatusCode);
        await t.RunJobAsync(tenant, id);
        return await admin.GetJsonAsync($"api/v1/migrations/confluence/{id}");
    }

    [Fact]
    public async Task Linked_page_exposes_confluence_link_syncs_new_version_and_resolves_by_url()
    {
        fx.Confluence.Seed();
        var (tenant, admin, _) = await _identity.TenantWithAdminAsync();

        using (var saveConn = await admin.PutAsync("api/v1/migrations/confluence/connection", new { url = Url, token = Token }))
        {
            Assert.Equal(HttpStatusCode.OK, saveConn.StatusCode);
        }

        await RunMigrationAsync(this, tenant, admin);

        var home = Id((await admin.GetJsonAsync("api/v1/spaces/ENG/tree")).EnumerateArray().Single(n => n.GetProperty("title").GetString() == "Home"));
        var guide = Id((await admin.GetJsonAsync($"api/v1/spaces/ENG/tree?parentId={home}")).EnumerateArray().Single(n => n.GetProperty("title").GetString() == "Guide"));

        var link = await admin.GetJsonAsync($"api/v1/content/{guide}/confluence?probe=true");
        Assert.Equal("101", link.GetProperty("sourceContentId").GetString());
        Assert.Contains("pageId=101", link.GetProperty("confluenceUrl").GetString()!, StringComparison.Ordinal);
        Assert.Equal(2, link.GetProperty("latestImportedVersion").GetInt32());
        Assert.False(link.GetProperty("hasRemoteUpdate").GetBoolean());

        using (var missing = await admin.GetAsync($"api/v1/content/{Guid.NewGuid()}/confluence"))
        {
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        var engPages = fx.Confluence.Pages["eng"];
        var idx = engPages.FindIndex(p => p.Page.SourceContentId == "101");
        var fp = engPages[idx];
        var now = DateTimeOffset.UtcNow;
        fp.Versions.Add(new SourceVersion("101", 3, "Guide", "<p>per-page sync</p>", "ali", "Ali", now, "v3", true));
        engPages[idx] = fp with { Page = fp.Page with { CurrentVersionNumber = 3 } };

        link = await admin.GetJsonAsync($"api/v1/content/{guide}/confluence?probe=true");
        Assert.True(link.GetProperty("hasRemoteUpdate").GetBoolean());

        using var sync = await admin.PostAsync($"api/v1/content/{guide}/confluence/sync", new { });
        var syncBody = await ReadAsync(sync);
        Assert.True(syncBody.GetProperty("changed").GetBoolean());
        Assert.Equal(1, syncBody.GetProperty("versionsImported").GetInt32());
        Assert.Equal(3, syncBody.GetProperty("remoteVersion").GetInt32());

        using var again = await admin.PostAsync($"api/v1/content/{guide}/confluence/sync", new { });
        Assert.False((await ReadAsync(again)).GetProperty("changed").GetBoolean());

        var pageUrl = $"{Url}/pages/viewpage.action?pageId=101";
        using var resolved = await admin.PostAsync("api/v1/confluence/resolve-page", new { pageUrl });
        var hit = await ReadAsync(resolved);
        Assert.Equal(guide, hit.GetProperty("contentId").GetGuid());
        Assert.Equal("ENG", hit.GetProperty("spaceKey").GetString());
        Assert.Equal("Guide", hit.GetProperty("title").GetString());

        var sourceSystem = link.GetProperty("sourceSystem").GetString()!;
        var bySource = await admin.GetJsonAsync(
            $"api/v1/integrations/jira/migrated-pages/resolve?sourceSystem={Uri.EscapeDataString(sourceSystem)}&sourceContentId=101");
        Assert.Equal(guide, bySource.GetProperty("contentId").GetGuid());
        Assert.Equal("Guide", bySource.GetProperty("title").GetString());
    }
}