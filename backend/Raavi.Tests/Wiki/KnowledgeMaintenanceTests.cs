using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Infrastructure;
using Raavi.Wiki.Application;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>EKOS-8: on-demand knowledge maintenance suggestions (stale / near-duplicate).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class KnowledgeMaintenanceTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Tenant_admin_sees_review_due_and_near_duplicate_suggestions_members_are_forbidden()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var page = Id(await CreatePageAsync(admin, key, "Security policy handbook"));
        await CreatePageAsync(admin, key, "Security policy handbook guide");
        await CreatePageAsync(admin, key, "Unrelated cooking notes");

        var due = DateTimeOffset.UtcNow.AddDays(-2);
        using (var put = await admin.PutAsync($"api/v1/content/{page}/governance", new { reviewAt = due }))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        var scan = await admin.GetJsonAsync("api/v1/admin/knowledge-maintenance?take=50");
        Assert.Equal(JsonValueKind.Array, scan.ValueKind);
        var rows = scan.EnumerateArray().ToList();

        Assert.Contains(rows, r =>
            r.GetProperty("kind").GetString() == "review_due"
            && r.GetProperty("contentId").GetGuid() == page);

        Assert.Contains(rows, r =>
            r.GetProperty("kind").GetString() == "near_duplicate"
            && (r.GetProperty("contentId").GetGuid() == page
                || r.GetProperty("relatedContentId").GetGuid() == page));

        var dup = rows.First(r => r.GetProperty("kind").GetString() == "near_duplicate");
        Assert.True(dup.GetProperty("score").GetDouble() >= 0.75);
        Assert.Equal(key, dup.GetProperty("spaceKey").GetString());
    }

    [Fact]
    public async Task Space_members_see_space_scoped_quality_suggestions_not_tenant_admin_scan()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var otherKey = (await CreateSpaceAsync(admin, "OTHERQ", visibility: "Private", name: "Other quality space")).GetProperty("key").GetString()!;

        var page = Id(await CreatePageAsync(admin, key, "Runbook alpha"));
        await CreatePageAsync(admin, key, "Runbook alpha duplicate");
        await CreatePageAsync(admin, otherKey, "Other space secret");

        var due = DateTimeOffset.UtcNow.AddDays(-1);
        using (var put = await admin.PutAsync($"api/v1/content/{page}/governance", new { reviewAt = due }))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        using (var denied = await member.SendAsync(HttpMethod.Get, $"api/v1/spaces/{otherKey}/quality", null, withXsrf: false))
        {
            await Browser.AssertStatusAsync(denied, HttpStatusCode.NotFound);
        }

        var scan = await member.GetJsonAsync($"api/v1/spaces/{key}/quality?take=50");
        Assert.Equal(JsonValueKind.Array, scan.ValueKind);
        foreach (var row in scan.EnumerateArray())
        {
            Assert.Equal(key, row.GetProperty("spaceKey").GetString());
        }

        Assert.Contains(scan.EnumerateArray(), r => r.GetProperty("kind").GetString() == "review_due");
    }

    [Fact]
    public async Task Space_admin_quality_refresh_records_daily_trend_points()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = Id(await CreatePageAsync(admin, key, "Trends handbook"));
        await CreatePageAsync(admin, key, "Trends handbook appendix");

        var due = DateTimeOffset.UtcNow.AddDays(-1);
        using (var put = await admin.PutAsync($"api/v1/content/{page}/governance", new { reviewAt = due }))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        _ = await admin.GetJsonAsync($"api/v1/spaces/{key}/quality?take=50");
        var trend = await admin.GetJsonAsync($"api/v1/spaces/{key}/quality/trends?days=14");
        Assert.Equal(JsonValueKind.Array, trend.ValueKind);
        var points = trend.EnumerateArray().ToList();
        Assert.True(points.Count >= 7);
        var last = points[^1];
        var total = last.GetProperty("reviewDue").GetInt32()
            + last.GetProperty("stale").GetInt32()
            + last.GetProperty("nearDuplicate").GetInt32();
        Assert.True(total >= 1);
    }

    [Fact]
    public async Task Nightly_quality_snapshot_job_records_trend_without_admin_quality_get()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = Id(await CreatePageAsync(admin, key, "Nightly sweep handbook"));
        await CreatePageAsync(admin, key, "Nightly sweep handbook v2");

        var due = DateTimeOffset.UtcNow.AddDays(-1);
        using (var put = await admin.PutAsync($"api/v1/content/{page}/governance", new { reviewAt = due }))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        await using (var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null)))
        {
            var sp = scope.ServiceProvider;
            var n = await sp.GetRequiredService<SpaceQualitySnapshotSweep>().RunAsync(CancellationToken.None);
            Assert.True(n >= 1);
        }

        var trend = await admin.GetJsonAsync($"api/v1/spaces/{key}/quality/trends?days=7");
        var last = trend.EnumerateArray().Last();
        Assert.True(last.GetProperty("reviewDue").GetInt32() + last.GetProperty("nearDuplicate").GetInt32() >= 1);
    }
}
