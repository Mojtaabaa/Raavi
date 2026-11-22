using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Infrastructure;
using Raavi.Wiki.Application;
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Recurring task materialization (Stage E2).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskRecurrenceTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Daily_series_materializes_idempotent_instances()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        const string anchor = "2026-12-01";
        var task = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Standup notes", dueDate = anchor }));
        var taskId = task.GetProperty("id").GetGuid();

        await ReadAsync(await admin.PutAsync($"api/v1/tasks/{taskId}/recurrence", new
        {
            active = true,
            frequency = "Daily",
            interval = 1,
            dueOffsetDays = 0,
        }));

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var job = scope.ServiceProvider.GetRequiredService<TaskRecurrenceMaterializeJob>();
        await job.ExecuteAsync(new TaskRecurrenceMaterializeArgs(), CancellationToken.None);
        await job.ExecuteAsync(new TaskRecurrenceMaterializeArgs(), CancellationToken.None);

        var instances = (await admin.GetJsonAsync($"api/v1/tasks/{taskId}/recurrence/instances")).EnumerateArray().ToList();
        Assert.True(instances.Count >= 2);
        Assert.All(instances, i => Assert.NotEqual(taskId, i.GetProperty("taskId").GetGuid()));
        var titles = await db.WorkTasks.AsNoTracking()
            .Where(t => t.RecurrenceSeriesId == taskId)
            .Select(t => t.Title)
            .Distinct()
            .ToListAsync();
        Assert.Single(titles);
        Assert.Equal("Standup notes", titles[0]);
    }

    [Fact]
    public async Task Recurrence_rejects_materialized_copy()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var series = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Series", dueDate = "2026-12-01" }));
        var seriesId = series.GetProperty("id").GetGuid();
        await ReadAsync(await admin.PutAsync($"api/v1/tasks/{seriesId}/recurrence", new { active = true, frequency = "Daily", interval = 1 }));

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        await scope.ServiceProvider.GetRequiredService<TaskRecurrenceMaterializeJob>()
            .ExecuteAsync(new TaskRecurrenceMaterializeArgs(), CancellationToken.None);

        var childId = (await admin.GetJsonAsync($"api/v1/tasks/{seriesId}/recurrence/instances")).EnumerateArray().First().GetProperty("taskId").GetGuid();
        using var bad = await admin.PutAsync($"api/v1/tasks/{childId}/recurrence", new { active = true, frequency = "Daily", interval = 1 });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);
    }
}