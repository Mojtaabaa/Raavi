using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Integrations.Connectors;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Page↔Jira linking: create/link/unlink with FakeIssueTracker; Raavi owns relationships.</summary>
[Collection(SqlTestGroup.Name)]
public sealed class PageIssueLinkTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Create_link_unlink_keeps_relationship_authority_in_raavi()
    {
        fx.Tracker.Reset();
        fx.Tracker.Respond = req =>
        {
            var path = req.Url.AbsolutePath;
            if (req.Method == "POST" && path.EndsWith("/rest/api/2/issue", StringComparison.Ordinal))
            {
                return (HttpStatusCode.Created, """{"id":"10001","key":"WIKI-9"}""");
            }

            if (path.Contains("/remotelink", StringComparison.Ordinal))
            {
                if (req.Method == "GET")
                {
                    return (HttpStatusCode.OK, "[]");
                }

                if (req.Method is "POST" or "PUT")
                {
                    return (HttpStatusCode.Created, """{"id":"9001"}""");
                }

                if (req.Method == "DELETE")
                {
                    return (HttpStatusCode.NoContent, "");
                }
            }

            if (path.Contains("/issue/10001", StringComparison.Ordinal) || path.Contains("/issue/WIKI-9", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"10001","key":"WIKI-9","fields":{"summary":"From Raavi","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"WIKI"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
            }

            if (path.EndsWith("/rest/api/2/project", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """[{"id":"10000","key":"WIKI","name":"Wiki"}]""");
            }

            return (HttpStatusCode.NotFound, "{}");
        };

        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "Jira DC", kind = "Jira", baseUrl = "https://jira.example.test", token = "jira-token" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        var space = await CreateSpaceAsync(admin);
        var key = space.GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Spec");
        var pageId = Id(page);
        using (var pub = await admin.PostAsync($"api/v1/content/{pageId}/publish", new { }))
        {
            _ = pub.StatusCode;
        }

        var created = await ReadAsync(await admin.PostAsync($"api/v1/pages/{pageId}/jira-links/create", new
        {
            connectorId,
            projectKey = "WIKI",
            issueTypeId = "10000",
            summary = "From selection",
            description = "Body",
            quote = new { exact = "Selected requirement text", prefix = "pre ", suffix = " post" },
        }));

        Assert.Equal("WIKI-9", created.GetProperty("issueKey").GetString());
        Assert.Equal("Synced", created.GetProperty("syncState").GetString());
        Assert.Equal("CreatedFromRaavi", created.GetProperty("source").GetString());
        var linkId = created.GetProperty("id").GetGuid();
        Assert.Contains(created.GetProperty("contexts").EnumerateArray(), x => x.GetProperty("exact").GetString() == "Selected requirement text");
        Assert.Single((await admin.GetJsonAsync($"api/v1/pages/{pageId}/jira-links")).EnumerateArray());

        var edges = await admin.GetJsonAsync($"api/v1/content/{pageId}/relationships");
        Assert.Contains(edges.EnumerateArray(), r =>
            r.GetProperty("origin").GetString() == "Integration"
            && r.GetProperty("sourceSystem").GetString() == "jira"
            && (r.GetProperty("targetExternalKey").GetString() ?? string.Empty).Contains("10001", StringComparison.Ordinal)
            && !r.GetProperty("canRemove").GetBoolean());

        var linked = await ReadAsync(await admin.PostAsync($"api/v1/pages/{pageId}/jira-links", new { connectorId, issueKeyOrId = "WIKI-9" }));
        Assert.Equal(linkId, linked.GetProperty("id").GetGuid());

        using (var del = await admin.DeleteAsync($"api/v1/pages/{pageId}/jira-links/{linkId}"))
        {
            await Browser.AssertStatusAsync(del, HttpStatusCode.NoContent);
        }

        Assert.Empty((await admin.GetJsonAsync($"api/v1/pages/{pageId}/jira-links")).EnumerateArray());
        Assert.DoesNotContain(
            (await admin.GetJsonAsync($"api/v1/content/{pageId}/relationships")).EnumerateArray(),
            r => r.GetProperty("origin").GetString() == "Integration" && r.GetProperty("sourceSystem").GetString() == "jira");
        Assert.Contains(fx.Tracker.Received, r => r.Method == "POST" && r.Url.AbsolutePath.EndsWith("/rest/api/2/issue", StringComparison.Ordinal));
    }

    /// <summary>Confluence migration runs in Hangfire with no <see cref="ICurrentUser"/>; Jira link import must not depend on <see cref="IPageTextReader"/>.</summary>
    [Fact]
    public async Task ImportFromMigration_creates_links_without_an_interactive_user_session()
    {
        fx.Tracker.Reset();
        fx.Tracker.Respond = req =>
        {
            var path = req.Url.AbsolutePath;
            if (path.Contains("/issue/WIKI-9", StringComparison.Ordinal) || path.Contains("/issue/10001", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, """{"id":"10001","key":"WIKI-9","fields":{"summary":"Imported","status":{"name":"Open"},"issuetype":{"name":"Task"},"project":{"key":"WIKI"},"priority":{"name":"Medium"},"assignee":null,"created":"2026-11-01T00:00:00.000+0000","updated":"2026-11-01T00:00:00.000+0000"}}""");
            }

            if (path.Contains("/remotelink", StringComparison.Ordinal))
            {
                return req.Method == "GET" ? (HttpStatusCode.OK, "[]") : (HttpStatusCode.Created, """{"id":"9001"}""");
            }

            return (HttpStatusCode.NotFound, "{}");
        };

        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        using (var c = await admin.PostAsync("api/v1/integrations/connectors", new { name = "Jira DC", kind = "Jira", baseUrl = "https://jira.example.test", token = "jira-token" }))
        {
            await ReadAsync(c);
        }

        var connectorId = (await admin.GetJsonAsync("api/v1/integrations/jira/connectors")).EnumerateArray().First().GetProperty("id").GetGuid();
        var space = await CreateSpaceAsync(admin);
        var key = space.GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Migrated spec");
        var pageId = Id(page);
        using (var pub = await admin.PostAsync($"api/v1/content/{pageId}/publish", new { }))
        {
            _ = pub.StatusCode;
        }

        using var scope = fx.Api.Services.GetRequiredService<ITenantScopeFactory>().CreateScope(
            new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        await using (scope.ConfigureAwait(false))
        {
            var links = scope.ServiceProvider.GetRequiredService<PageIssueLinkService>();
            var result = await links.ImportFromMigrationAsync(adminId, pageId, connectorId, ["WIKI-9"], CancellationToken.None);
            Assert.Equal(1, result.Linked);
            Assert.Equal(0, result.Failed);
        }

        Assert.Single((await admin.GetJsonAsync($"api/v1/pages/{pageId}/jira-links")).EnumerateArray());
    }
}
