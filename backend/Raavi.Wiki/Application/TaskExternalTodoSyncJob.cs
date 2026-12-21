using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskExternalTodoSyncArgs(int Version = 1);

/// <summary>Pulls Microsoft To Do / Google completion state for users who have pushed tasks (every 30 minutes per tenant).</summary>
public sealed class TaskExternalTodoSyncJob(WikiDbContext db, TaskExternalTodoSyncService sync) : ITenantJob<TaskExternalTodoSyncArgs>
{
    public const string RecurringJobId = "system:task-external-todo-sync";

    public async Task ExecuteAsync(TaskExternalTodoSyncArgs args, CancellationToken cancellationToken)
    {
        var userIds = await db.TaskExternalTodoLinks.AsNoTracking()
            .Select(l => l.UserId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var userId in userIds)
        {
            await sync.SyncInboundCompletionsAsync(userId, cancellationToken).ConfigureAwait(false);
        }
    }
}