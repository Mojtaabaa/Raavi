using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Confidential task visibility (participants only; no tenant-admin bypass).</summary>
public sealed class TaskVisibilityService(WikiDbContext db, ICurrentUser current)
{
    public Guid UserId => current.UserId;

    public IQueryable<WorkTask> ApplyViewFilter(IQueryable<WorkTask> query, Guid userId) =>
        query.Where(t => t.Visibility != WorkTaskVisibility.Confidential
            || t.CreatedBy == userId
            || t.AssigneeId == userId
            || db.TaskAssignees.Any(a => a.TaskId == t.Id && a.UserId == userId && a.RemovedAt == null)
            || db.TaskWatchers.Any(w => w.TaskId == t.Id && w.UserId == userId));

    public Task<bool> CanViewAsync(WorkTask task, CancellationToken ct) =>
        task.Visibility != WorkTaskVisibility.Confidential
            ? Task.FromResult(true)
            : IsParticipantAsync(task, current.UserId, ct);

    public async Task<bool> IsParticipantAsync(WorkTask task, Guid userId, CancellationToken ct)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        if (task.CreatedBy == userId || task.AssigneeId == userId)
        {
            return true;
        }

        if (await db.TaskAssignees.AsNoTracking().AnyAsync(
                a => a.TaskId == task.Id && a.UserId == userId && a.RemovedAt == null, ct).ConfigureAwait(false))
        {
            return true;
        }

        return await db.TaskWatchers.AsNoTracking().AnyAsync(w => w.TaskId == task.Id && w.UserId == userId, ct).ConfigureAwait(false);
    }
}