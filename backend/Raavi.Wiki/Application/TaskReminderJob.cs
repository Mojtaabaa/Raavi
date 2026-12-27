using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskReminderSweepArgs(int Version = 1);

/// <summary>
/// Delivers due-date reminders for open tasks (idempotent per reminder row + due date).
/// In-app notifications require a linked page on the task (<see cref="WorkTask.ContentId"/>).
/// </summary>
public sealed class TaskReminderJob(WikiDbContext db, IClock clock) : ITenantJob<TaskReminderSweepArgs>
{
    public const string RecurringJobId = "system:task-reminders";
    public const string NotificationKindDueSoon = "task.due_soon";

    /// <summary>Due reminders fire relative to 09:00 UTC on the due date.</summary>
    public static DateTimeOffset DueAnchorUtc(DateOnly due) =>
        new(due.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc), TimeSpan.Zero);

    public async Task ExecuteAsync(TaskReminderSweepArgs args, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var horizon = now.AddHours(2);
        var rows = await (
                from r in db.TaskReminders
                join t in db.WorkTasks on r.TaskId equals t.Id
                where (r.InApp || r.Email)
                      && t.Status == WorkTaskStatus.Open
                      && t.DueDate != null
                      && t.ArchivedAt == null
                select new { Reminder = r, Task = t })
            .Take(2000)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return;
        }

        var taskIds = rows.Select(x => x.Task.Id).Distinct().ToList();
        var assignees = await db.TaskAssignees.AsNoTracking()
            .Where(a => taskIds.Contains(a.TaskId) && a.RemovedAt == null)
            .Select(a => new { a.TaskId, a.UserId })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var assigneesByTask = assignees.GroupBy(a => a.TaskId).ToDictionary(g => g.Key, g => g.Select(x => x.UserId).ToList());

        foreach (var row in rows)
        {
            var task = row.Task;
            var reminder = row.Reminder;
            var due = task.DueDate!.Value;
            var dueKey = due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.Equals(reminder.LastDeliveredForDueDate, dueKey, StringComparison.Ordinal))
            {
                continue;
            }

            var fireAt = DueAnchorUtc(due).AddMinutes(-reminder.MinutesBefore);
            if (fireAt > horizon || fireAt < now.AddHours(-6))
            {
                continue;
            }

            var recipients = new HashSet<Guid>();
            if (task.AssigneeId is { } primary)
            {
                recipients.Add(primary);
            }

            if (assigneesByTask.TryGetValue(task.Id, out var list))
            {
                foreach (var userId in list)
                {
                    recipients.Add(userId);
                }
            }

            if (recipients.Count == 0)
            {
                continue;
            }

            var excerpt = dueKey;
            var eventId = EventId(reminder.Id, dueKey);
            if (reminder.InApp && task.ContentId is { } contentId && contentId != Guid.Empty)
            {
                foreach (var recipient in recipients)
                {
                    db.Notifications.Add(Notification.Create(
                        eventId, recipient, NotificationKindDueSoon, task.SpaceId, contentId, null, recipient, task.Title, excerpt, reminder.Email, now));
                }
            }

            reminder.MarkDelivered(dueKey, now);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Guid EventId(Guid reminderId, string dueKey) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{reminderId:N}|task-due|{dueKey}"))[..16]);
}