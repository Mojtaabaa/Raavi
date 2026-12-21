using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Time;
using Raavi.Tests.Infrastructure;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Task due reminders (Stage E1).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskReminderTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; } = now;
    }

    [Fact]
    public async Task Due_reminder_creates_in_app_notification_for_assignee_with_linked_page()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = Id(await CreatePageAsync(admin, key, "Spec"));
        const string due = "2026-12-01";
        var task = await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new
        {
            title = "Finish spec",
            contentId = page,
            dueDate = due,
            assigneeId = memberId,
        }));
        var taskId = task.GetProperty("id").GetGuid();

        var saved = await ReadAsync(await admin.PutAsync($"api/v1/tasks/{taskId}/reminders", new
        {
            reminders = new[] { new { minutesBefore = 60, inApp = true, email = false } },
        }));
        Assert.Single(saved.EnumerateArray());

        var dueDate = DateOnly.Parse(due, CultureInfo.InvariantCulture);
        var fireAt = TaskReminderJob.DueAnchorUtc(dueDate).AddMinutes(-60);
        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Raavi.Wiki.Persistence.WikiDbContext>();
        var job = new TaskReminderJob(db, new FixedClock(fireAt.AddMinutes(1)));
        await job.ExecuteAsync(new TaskReminderSweepArgs(), CancellationToken.None);

        var kinds = (await member.GetJsonAsync("api/v1/notifications")).GetProperty("items").EnumerateArray()
            .Select(n => n.GetProperty("kind").GetString()).ToArray();
        Assert.Contains(TaskReminderJob.NotificationKindDueSoon, kinds);
    }

    [Fact]
    public async Task Reminders_accept_unsaved_due_date_in_body()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var taskId = (await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Due soon" }))).GetProperty("id").GetGuid();
        const string due = "2026-12-15";
        using var r = await admin.PutAsync($"api/v1/tasks/{taskId}/reminders", new
        {
            dueDate = due,
            reminders = new[] { new { minutesBefore = 30, inApp = true, email = false } },
        });
        r.EnsureSuccessStatusCode();
        var body = await ReadAsync(r);
        Assert.Single(body.EnumerateArray());
    }

    [Fact]
    public async Task Reminders_require_a_due_date()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var taskId = (await ReadAsync(await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "No due" }))).GetProperty("id").GetGuid();
        using var r = await admin.PutAsync($"api/v1/tasks/{taskId}/reminders", new
        {
            reminders = new[] { new { minutesBefore = 15, inApp = true, email = false } },
        });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, r.StatusCode);
    }
}