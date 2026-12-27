using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Agents.Persistence;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class WikiPageUpdateAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static object UpdateArgs(Guid pageId, string title, object body, string? changeSummary = null) => new
    {
        pageId,
        title,
        body,
        changeSummary,
    };

    private static async Task<Guid> PrepareUpdateAsync(Browser browser, Guid pageId, string title, object body)
    {
        var prepare = await browser.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageUpdate,
            channel = AgentChannels.Mcp,
            clientId = "update-test",
            arguments = UpdateArgs(pageId, title, body),
        });
        return prepare.GetProperty("operationId").GetGuid();
    }

    private async Task BackdateExpiryAsync(IdentityTestKit.TestTenant tenant, Guid opId)
    {
        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var db = scope.ServiceProvider.GetRequiredService<AgentsDbContext>();
        var op = await db.Operations.FirstAsync(o => o.Id == opId);
        await db.Operations.Where(o => o.Id == opId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.ExpiresAt, _ => DateTimeOffset.UtcNow.AddHours(-1)));
    }

    [Fact]
    public async Task Prepare_approve_commit_update_round_trip()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Original", body: Doc("hello"));
        var pageId = page.GetProperty("id").GetGuid();

        var opId = await PrepareUpdateAsync(admin, pageId, "Updated title", Doc("hello", "world"));
        var preview = (await admin.GetJsonAsync($"api/v1/agent-operations/{opId}")).GetProperty("preview");
        Assert.Equal("Original", preview.GetProperty("title").GetProperty("before").GetString());
        Assert.Equal("Updated title", preview.GetProperty("title").GetProperty("after").GetString());

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        var commit = await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.Equal("Updated title", commit.GetProperty("result").GetProperty("title").GetString());

        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal("Updated title", loaded.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Reject_and_expired_prevent_update()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "No change");
        var pageId = page.GetProperty("id").GetGuid();

        var rejected = await PrepareUpdateAsync(admin, pageId, "Rejected title", Doc("x"));
        await admin.PostOkAsync($"api/v1/agent-operations/{rejected}/reject", new { reason = "no" });
        using var rejectCommit = await admin.PostAsync($"api/v1/agent-operations/{rejected}/commit", new { });
        Assert.Equal(HttpStatusCode.Conflict, rejectCommit.StatusCode);

        var expired = await PrepareUpdateAsync(admin, pageId, "Expired title", Doc("y"));
        await admin.PostOkAsync($"api/v1/agent-operations/{expired}/approve", new { });
        await BackdateExpiryAsync(tenant, expired);
        using var expiredCommit = await admin.PostAsync($"api/v1/agent-operations/{expired}/commit", new { });
        await Browser.AssertStatusAsync(expiredCommit, HttpStatusCode.Conflict, "agent.expired");
    }

    [Fact]
    public async Task Stale_revision_after_prepare_or_approve_blocks_commit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Race");
        var pageId = page.GetProperty("id").GetGuid();

        var opBefore = await PrepareUpdateAsync(admin, pageId, "Via agent", Doc("agent"));
        var (_, etag1) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}");
        await UpdatePageAsync(admin, pageId, etag1, "Direct edit", Doc("direct"));

        await admin.PostOkAsync($"api/v1/agent-operations/{opBefore}/approve", new { });
        var (_, etag2) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}");
        await UpdatePageAsync(admin, pageId, etag2, "Again", Doc("again"));

        using var commitLate = await admin.PostAsync($"api/v1/agent-operations/{opBefore}/commit", new { });
        Assert.False(commitLate.IsSuccessStatusCode);

        var final = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal("Again", final.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Double_commit_and_concurrent_commit_are_idempotent()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Once");
        var pageId = page.GetProperty("id").GetGuid();
        var opId = await PrepareUpdateAsync(admin, pageId, "Committed once", Doc("v2"));
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });

        var first = admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var second = admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Task.WhenAll(first, second);
        using var r1 = await first;
        using var r2 = await second;
        Assert.True(r1.IsSuccessStatusCode || r2.IsSuccessStatusCode);

        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal("Committed once", loaded.GetProperty("title").GetString());
        Assert.True(loaded.GetProperty("version").GetInt32() >= 1);
    }

    [Fact]
    public async Task Invalid_body_and_cross_tenant_access_blocked()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (other, otherAdmin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Mine");
        var pageId = page.GetProperty("id").GetGuid();

        using var badPrepare = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageUpdate,
            channel = AgentChannels.Mcp,
            arguments = UpdateArgs(pageId, "x", new { schema = "raavi.doc", schemaVersion = 99, doc = new { type = "doc", content = Array.Empty<object>() } }),
        });
        Assert.False(badPrepare.IsSuccessStatusCode);

        var opId = await PrepareUpdateAsync(admin, pageId, "Mine", Doc("ok"));
        using var otherGet = await otherAdmin.GetAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(HttpStatusCode.NotFound, otherGet.StatusCode);
    }

    [Fact]
    public async Task Commit_fails_when_page_no_longer_editable()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Archive me");
        var pageId = page.GetProperty("id").GetGuid();
        var opId = await PrepareUpdateAsync(admin, pageId, "Too late", Doc("late"));
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });

        await ConditionalAsync(admin, HttpMethod.Post, $"api/v1/content/{pageId}/archive", null);

        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Pat_prepares_update_session_approves_pat_commits()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "MCP path");
        var pageId = page.GetProperty("id").GetGuid();

        var prepare = await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageUpdate,
            channel = AgentChannels.Mcp,
            clientId = "mcp",
            arguments = UpdateArgs(pageId, "MCP updated", Doc("from mcp")),
        });
        var opId = prepare.GetProperty("operationId").GetGuid();
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await pat.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });

        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal("MCP updated", loaded.GetProperty("title").GetString());
    }
}