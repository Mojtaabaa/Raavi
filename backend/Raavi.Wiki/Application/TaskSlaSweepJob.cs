using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskSlaSweepArgs(int Version = 1);

/// <summary>Marks open tasks past <see cref="Domain.WorkTask.SlaResolveBy"/> and emits <c>task.sla.breached</c> (Stage E4).</summary>
public sealed class TaskSlaSweepJob(WikiDbContext db, IClock clock) : ITenantJob<TaskSlaSweepArgs>
{
    public const string RecurringJobId = "system:task-sla";

    public async Task ExecuteAsync(TaskSlaSweepArgs args, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var rows = await db.WorkTasks
            .Where(t => t.Status == Domain.WorkTaskStatus.Open && t.ArchivedAt == null && t.SlaResolveBy != null && t.SlaBreachedAt == null && t.SlaResolveBy < now)
            .Take(200)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return;
        }

        foreach (var task in rows)
        {
            if (!task.TryMarkSlaBreached(now))
            {
                continue;
            }

            db.Publish(WikiEventTypes.TaskSlaBreached, new WikiEvent(task.SpaceId, task.ContentId, Guid.Empty, task.Title, null, task.Id), now);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}