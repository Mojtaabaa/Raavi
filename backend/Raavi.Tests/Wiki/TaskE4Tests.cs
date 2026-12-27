using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Infrastructure;
using Raavi.Wiki.Application;
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Task automation, bulk ops, SLA (Stage E4).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskE4Tests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; } = now;
    }

    [Fact]
    public async Task Task_workflow_notifies_assignee()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var workflow = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/workflows", new
        {
            name = "Task intake",
            trigger = "task.created",
            actions = new object[] { new { type = "Notify", recipients = "Actor", message = "You received a high task" } },
        }));
        var workflowId = workflow.GetProperty("id").GetGuid();
        var page = Id(await CreatePageAsync(admin, key, "Spec"));

        using (var created = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new
        {
            title = "Escalation",
            priority = "High",
            contentId = page,
            assigneeId = memberId,
        }))
        {
            Assert.True(created.IsSuccessStatusCode);
        }

        await _kit.DispatchOutboxAsync();
        var runs = (await admin.GetJsonAsync($"api/v1/workflows/{workflowId}/runs")).EnumerateArray().ToArray();
        Assert.Contains(runs, r => r.GetProperty("status").GetString() == "Succeeded");
        var inbox = await admin.GetJsonAsync("api/v1/notifications");
        var note = Assert.Single(inbox.GetProperty("items").EnumerateArray(), n => n.GetProperty("excerpt").GetString() == "You received a high task");
        Assert.Equal("workflow", note.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task Bulk_archive_succeeds_for_owned_tasks_only()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var t1 = (await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Bulk A" }))).GetProperty("id").GetGuid();
        var t2 = (await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Bulk B" }))).GetProperty("id").GetGuid();

        using var bulk = await admin.PostAsync($"api/v1/spaces/{key}/tasks/bulk", new { operation = "archive", taskIds = new[] { t1, t2 } });
        var body = await ReadAsync(bulk);
        Assert.Equal(2, body.GetProperty("succeeded").GetInt32());
        Assert.Equal(0, body.GetProperty("failed").GetInt32());

        var list = await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks?archived=true");
        Assert.Equal(2, list.GetArrayLength());
    }

    [Fact]
    public async Task Sla_sweep_marks_breach_and_emits_event()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "SLA task" }));
        var id = task.GetProperty("id").GetGuid();
        var revision = task.GetProperty("revision").GetInt32();
        var past = DateTimeOffset.UtcNow.AddHours(-1);
        using (var put = await admin.SendAsync(HttpMethod.Put, $"api/v1/tasks/{id}", new { title = "SLA task", slaResolveBy = past.ToString("O", CultureInfo.InvariantCulture) }, withXsrf: true, ifMatch: $"\"r{revision}\""))
        {
            Assert.True(put.IsSuccessStatusCode);
        }

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        await new TaskSlaSweepJob(db, new FixedClock(DateTimeOffset.UtcNow)).ExecuteAsync(new TaskSlaSweepArgs(), CancellationToken.None);

        var row = await db.WorkTasks.AsNoTracking().FirstAsync(t => t.Id == id);
        Assert.NotNull(row.SlaBreachedAt);
        Assert.True(await db.Outbox.AsNoTracking().AnyAsync(o => o.Type == WikiEventTypes.TaskSlaBreached));
    }
}