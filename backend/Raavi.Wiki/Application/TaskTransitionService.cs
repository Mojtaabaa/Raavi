using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskTransitionOptionDto(Guid ToStatusId, string? Key, string Name);

public sealed record TaskTransitionsDto(Guid FromStatusId, IReadOnlyList<TaskTransitionOptionDto> Allowed);

public sealed record TaskTransitionRequest(string? TransitionKey, Guid? ToStatusId);

/// <summary>Only supported path for task status changes after C1.</summary>
public sealed class TaskTransitionService(
    WikiDbContext db,
    WikiAuthorizer authz,
    TaskPermissionService taskPermissions,
    TaskVisibilityService visibility,
    ICurrentUser current,
    IClock clock,
    TaskWorkflowService workflows,
    TaskCompletionGuards guards,
    TaskExternalTodoSyncService externalTodoSync)
{
    public static readonly Error TransitionForbidden = new("task.transition_forbidden", "That status change is not allowed.", ErrorKind.Conflict);
    public static readonly Error TransitionUnknown = new("task.transition_unknown", "That transition is not valid.", ErrorKind.Validation);
    public static readonly Error NotFound = new("task.not_found", "Task was not found.", ErrorKind.NotFound);

    public async Task<Result<TaskTransitionsDto>> ListAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await LoadEditableAsync(taskId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskTransitionsDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        await workflows.EnsureTaskWorkflowAsync(task, ct).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var allowed = await AllowedTransitionsAsync(task, space, ct).ConfigureAwait(false);
        return Result<TaskTransitionsDto>.Success(new TaskTransitionsDto(task.StatusId!.Value, allowed));
    }

    public async Task<Result> TransitionAsync(Guid taskId, int expectedRevision, TaskTransitionRequest body, CancellationToken ct)
    {
        var loaded = await LoadEditableAsync(taskId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (!await visibility.CanViewAsync(task, ct).ConfigureAwait(false))
        {
            return Result.Failure(NotFound);
        }

        if (task.Revision != expectedRevision)
        {
            return Result.Failure(ETags.PreconditionFailed);
        }

        await workflows.EnsureTaskWorkflowAsync(task, ct).ConfigureAwait(false);

        var versionId = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == task.WorkflowDefinitionId && v.Version == task.WorkflowVersion)
            .Select(v => v.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (versionId == Guid.Empty)
        {
            return Result.Failure(TransitionUnknown);
        }

        var transitions = await db.TaskWorkflowTransitions.AsNoTracking().Where(t => t.VersionId == versionId).ToListAsync(ct).ConfigureAwait(false);
        var match = ResolveTransition(transitions, task.StatusId!.Value, body);
        if (match is null && body.ToStatusId is { } requestedTo && string.IsNullOrWhiteSpace(body.TransitionKey))
        {
            var targetKey = await db.TaskWorkflowStatuses.AsNoTracking()
                .Where(s => s.Id == requestedTo)
                .Select(s => s.Key)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (targetKey is not null)
            {
                var mappedTo = await db.TaskWorkflowStatuses.AsNoTracking()
                    .Where(s => s.VersionId == versionId && s.Key == targetKey)
                    .Select(s => s.Id)
                    .FirstOrDefaultAsync(ct).ConfigureAwait(false);
                if (mappedTo != Guid.Empty)
                {
                    match = ResolveTransition(transitions, task.StatusId!.Value, new TaskTransitionRequest(null, mappedTo));
                }
            }
        }

        if (match is null)
        {
            return Result.Failure(TransitionUnknown);
        }

        if (!await MayUseTransitionAsync(task, space, match, ct).ConfigureAwait(false))
        {
            return Result.Failure(TransitionForbidden);
        }

        var fromStatus = await db.TaskWorkflowStatuses.AsNoTracking().FirstAsync(s => s.Id == task.StatusId, ct).ConfigureAwait(false);
        var toStatus = await db.TaskWorkflowStatuses.FirstAsync(s => s.Id == match.ToStatusId, ct).ConfigureAwait(false);
        if (toStatus.RequiresCompleteGuards)
        {
            var block = await guards.EvaluateAsync(task, ct).ConfigureAwait(false);
            if (block is not null)
            {
                return Result.Failure(block);
            }
        }

        var now = clock.UtcNow;
        var fromDone = task.Status == WorkTaskStatus.Done;
        task.ApplyWorkflowStatus(toStatus, current.UserId, now);
        var publishedLifecycle = false;
        if (!fromDone && task.Status == WorkTaskStatus.Done)
        {
            db.Publish(WikiEventTypes.TaskCompleted, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
            publishedLifecycle = true;
        }
        else if (fromDone && task.Status == WorkTaskStatus.Open)
        {
            db.Publish(WikiEventTypes.TaskReopened, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
            publishedLifecycle = true;
        }

        if (!publishedLifecycle && fromStatus.Id != toStatus.Id)
        {
            db.Publish(
                WikiEventTypes.TaskStatusChanged,
                new WikiEvent(space.Space.Id, task.ContentId, current.UserId, $"{task.Title}: {fromStatus.Name} → {toStatus.Name}", null, task.Id),
                now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        if (!fromDone && task.Status == WorkTaskStatus.Done)
        {
            await externalTodoSync.CompleteExternalForTaskAsync(task.Id, ct).ConfigureAwait(false);
        }

        return Result.Success();
    }

    public Task<Result> TransitionByKeyAsync(Guid taskId, int expectedRevision, string transitionKey, CancellationToken ct) =>
        TransitionAsync(taskId, expectedRevision, new TaskTransitionRequest(transitionKey, null), ct);

    private static TaskWorkflowTransition? ResolveTransition(
        IReadOnlyList<TaskWorkflowTransition> transitions,
        Guid fromStatusId,
        TaskTransitionRequest body)
    {
        var from = transitions.Where(t => t.FromStatusId == fromStatusId);
        if (!string.IsNullOrWhiteSpace(body.TransitionKey))
        {
            return from.FirstOrDefault(t => string.Equals(t.Key, body.TransitionKey, StringComparison.OrdinalIgnoreCase));
        }

        if (body.ToStatusId is { } to)
        {
            return from.FirstOrDefault(t => t.ToStatusId == to);
        }

        return null;
    }

    private async Task<IReadOnlyList<TaskTransitionOptionDto>> AllowedTransitionsAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        var versionId = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == task.WorkflowDefinitionId && v.Version == task.WorkflowVersion)
            .Select(v => v.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (versionId == Guid.Empty || task.StatusId is null)
        {
            return [];
        }

        var rows = await db.TaskWorkflowTransitions.AsNoTracking()
            .Where(t => t.VersionId == versionId && t.FromStatusId == task.StatusId)
            .OrderBy(t => t.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        var result = new List<TaskTransitionOptionDto>();
        foreach (var t in rows)
        {
            if (await MayUseTransitionAsync(task, space, t, ct).ConfigureAwait(false))
            {
                result.Add(new TaskTransitionOptionDto(t.ToStatusId, t.Key, t.Name));
            }
        }

        return result;
    }

    private async Task<bool> MayUseTransitionAsync(WorkTask task, SpaceRights space, TaskWorkflowTransition transition, CancellationToken ct)
    {
        if (space.Space.Status != SpaceStatus.Active || !space.CanView)
        {
            return false;
        }

        var toStatus = await db.TaskWorkflowStatuses.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == transition.ToStatusId, ct).ConfigureAwait(false);
        if (toStatus is null)
        {
            return false;
        }

        if (toStatus.MapsToDone && task.Status != WorkTaskStatus.Done)
        {
            if (transition.RequiredPermission == TaskWorkflowTransitionPermissions.Administer)
            {
                return space.Can(PermissionAction.ManagePermissions);
            }

            return await MayMarkDoneAsync(task, space, ct).ConfigureAwait(false);
        }

        if (task.Status == WorkTaskStatus.Done && !toStatus.MapsToDone)
        {
            return await MayReopenAsync(task, space, ct).ConfigureAwait(false);
        }

        return transition.RequiredPermission switch
        {
            TaskWorkflowTransitionPermissions.Edit => await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false),
            TaskWorkflowTransitionPermissions.Administer => space.Can(PermissionAction.ManagePermissions),
            _ => await MayMarkDoneAsync(task, space, ct).ConfigureAwait(false),
        };
    }

    private async Task<bool> MayMarkDoneAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        if (!await TaskCompletionRules.HasResponsibleAssigneeAsync(db, task, ct).ConfigureAwait(false))
        {
            return await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false);
        }

        return await TaskCompletionRules.IsResponsibleAssigneeAsync(db, task, current.UserId, ct).ConfigureAwait(false);
    }

    private async Task<bool> MayReopenAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        if (await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false))
        {
            return true;
        }

        return await TaskCompletionRules.IsResponsibleAssigneeAsync(db, task, current.UserId, ct).ConfigureAwait(false);
    }

    private async Task<Result<(WorkTask Task, SpaceRights Space)>> LoadEditableAsync(Guid id, bool track, CancellationToken ct)
    {
        var task = await (track ? db.WorkTasks : db.WorkTasks.AsNoTracking()).FirstOrDefaultAsync(t => t.Id == id, ct).ConfigureAwait(false);
        if (task is null)
        {
            return Result<(WorkTask, SpaceRights)>.Failure(NotFound);
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == task.SpaceId, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<(WorkTask, SpaceRights)>.Failure(NotFound);
        }

        var rights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<(WorkTask, SpaceRights)>.Failure(NotFound);
        }

        if (!await visibility.CanViewAsync(task, ct).ConfigureAwait(false))
        {
            return Result<(WorkTask, SpaceRights)>.Failure(NotFound);
        }

        return Result<(WorkTask, SpaceRights)>.Success((task, rights));
    }
}
