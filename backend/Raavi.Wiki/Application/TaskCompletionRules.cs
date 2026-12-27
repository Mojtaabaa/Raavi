using Microsoft.EntityFrameworkCore;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Who may close or reopen a task (assignee-first).</summary>
internal static class TaskCompletionRules
{
    public static async Task<bool> HasResponsibleAssigneeAsync(WikiDbContext db, WorkTask task, CancellationToken ct)
    {
        if (task.AssigneeId is not null)
        {
            return true;
        }

        return await db.TaskAssignees.AsNoTracking().AnyAsync(
            a => a.TaskId == task.Id && a.RemovedAt == null && a.Role == TaskAssigneeRoles.Responsible,
            ct).ConfigureAwait(false);
    }

    public static async Task<bool> IsResponsibleAssigneeAsync(WikiDbContext db, WorkTask task, Guid userId, CancellationToken ct)
    {
        if (task.AssigneeId == userId)
        {
            return true;
        }

        return await db.TaskAssignees.AsNoTracking().AnyAsync(
            a => a.TaskId == task.Id && a.UserId == userId && a.RemovedAt == null && a.Role == TaskAssigneeRoles.Responsible,
            ct).ConfigureAwait(false);
    }
}