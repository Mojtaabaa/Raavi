using Microsoft.EntityFrameworkCore;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Shared complete guards for tasks (open children, mandatory checklist).</summary>
public sealed class TaskCompletionGuards(WikiDbContext db)
{
    public static readonly Error OpenChildren = new("task.open_children", "Complete all subtasks before closing this task.", ErrorKind.Conflict);
    public static readonly Error MandatoryIncomplete = new("task.mandatory_incomplete", "Complete all required checklist items first.", ErrorKind.Conflict);

    public async Task<Error?> EvaluateAsync(WorkTask task, CancellationToken ct)
    {
        if (task.BlockCompleteWhenOpenChildren
            && await db.WorkTasks.AsNoTracking().AnyAsync(
                c => c.ParentTaskId == task.Id && c.ArchivedAt == null && c.Status == WorkTaskStatus.Open, ct).ConfigureAwait(false))
        {
            return OpenChildren;
        }

        if (task.BlockCompleteWhenMandatoryIncomplete)
        {
            var checklistIds = db.TaskChecklists.AsNoTracking().Where(c => c.TaskId == task.Id).Select(c => c.Id);
            if (await db.TaskChecklistItems.AsNoTracking().AnyAsync(
                    i => checklistIds.Contains(i.ChecklistId) && i.IsRequired && !i.IsDone, ct).ConfigureAwait(false))
            {
                return MandatoryIncomplete;
            }
        }

        return null;
    }
}
