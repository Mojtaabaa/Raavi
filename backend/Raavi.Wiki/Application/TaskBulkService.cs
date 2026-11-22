using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskBulkRequest(
    string? Operation,
    IReadOnlyList<Guid>? TaskIds,
    string? Priority = null,
    Guid? ToStatusId = null,
    string? TransitionKey = null);

public sealed record TaskBulkItemResult(Guid TaskId, bool Ok, string? ErrorCode, string? Message);

public sealed record TaskBulkResult(IReadOnlyList<TaskBulkItemResult> Results, int Succeeded, int Failed);

/// <summary>Space-scoped bulk commands on native tasks (Stage E4). Each item is authorised independently.</summary>
public sealed class TaskBulkService(
    WikiDbContext db,
    SpaceService spaces,
    TaskService tasks,
    TaskTransitionService transitions,
    ICurrentUser current,
    IClock clock)
{
    public const int MaxTasks = 32;

    public static readonly Error Invalid = new("task.bulk_invalid", "The bulk request is not valid.", ErrorKind.Validation);

    public async Task<Result<TaskBulkResult>> RunAsync(string spaceKey, TaskBulkRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskBulkResult>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanWrite(PermissionAction.Edit))
        {
            return Result<TaskBulkResult>.Failure(WikiErrors.Forbidden);
        }

        var op = (body.Operation ?? string.Empty).Trim().ToLowerInvariant();
        var ids = body.TaskIds?.Distinct().ToList() ?? [];
        if (ids.Count is 0 or > MaxTasks)
        {
            return Result<TaskBulkResult>.Failure(Invalid);
        }

        var owned = await db.WorkTasks.AsNoTracking()
            .Where(t => ids.Contains(t.Id) && t.SpaceId == space.Space.Id)
            .Select(t => t.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        if (owned.Count != ids.Count)
        {
            return Result<TaskBulkResult>.Failure(new Error("task.not_found", "One or more tasks were not found.", ErrorKind.NotFound));
        }

        var results = new List<TaskBulkItemResult>(ids.Count);
        foreach (var id in ids)
        {
            var item = await RunOneAsync(op, id, body, ct).ConfigureAwait(false);
            results.Add(item);
        }

        var ok = results.Count(r => r.Ok);
        return Result<TaskBulkResult>.Success(new TaskBulkResult(results, ok, results.Count - ok));
    }

    private async Task<TaskBulkItemResult> RunOneAsync(string op, Guid id, TaskBulkRequest body, CancellationToken ct)
    {
        try
        {
            return op switch
            {
                "archive" => await MapAsync(await tasks.ArchiveAsync(id, restore: false, ct).ConfigureAwait(false), id),
                "restore" => await MapAsync(await tasks.ArchiveAsync(id, restore: true, ct).ConfigureAwait(false), id),
                "complete" => await TransitionKeyAsync(id, "complete", ct),
                "reopen" => await TransitionKeyAsync(id, "reopen", ct),
                "transition" => await TransitionAsync(id, body, ct),
                "priority" => await PriorityAsync(id, body.Priority, ct),
                _ => new TaskBulkItemResult(id, false, Invalid.Code, Invalid.Message),
            };
        }
        catch (DomainException ex)
        {
            return new TaskBulkItemResult(id, false, ex.Code, ex.Message);
        }
    }

    private async Task<TaskBulkItemResult> TransitionKeyAsync(Guid id, string key, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(id, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return new TaskBulkItemResult(id, false, loaded.Error!.Code, loaded.Error.Message);
        }

        var tr = await transitions.TransitionByKeyAsync(id, loaded.Value.Task.Revision, key, ct).ConfigureAwait(false);
        return tr.IsSuccess
            ? new TaskBulkItemResult(id, true, null, null)
            : new TaskBulkItemResult(id, false, tr.Error!.Code, tr.Error.Message);
    }

    private async Task<TaskBulkItemResult> TransitionAsync(Guid id, TaskBulkRequest body, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(id, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return new TaskBulkItemResult(id, false, loaded.Error!.Code, loaded.Error.Message);
        }

        var tr = await transitions.TransitionAsync(id, loaded.Value.Task.Revision, new TaskTransitionRequest(body.TransitionKey, body.ToStatusId), ct).ConfigureAwait(false);
        return tr.IsSuccess
            ? new TaskBulkItemResult(id, true, null, null)
            : new TaskBulkItemResult(id, false, tr.Error!.Code, tr.Error.Message);
    }

    private async Task<TaskBulkItemResult> PriorityAsync(Guid id, string? priority, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(priority) || !Enum.TryParse<WorkTaskPriority>(priority, true, out var p))
        {
            return new TaskBulkItemResult(id, false, TaskService.PriorityInvalid.Code, TaskService.PriorityInvalid.Message);
        }

        var loaded = await tasks.LoadForCollaborationAsync(id, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return new TaskBulkItemResult(id, false, loaded.Error!.Code, loaded.Error.Message);
        }

        var space = loaded.Value.Space;
        var task = await db.WorkTasks.FirstAsync(t => t.Id == id, ct).ConfigureAwait(false);
        var now = clock.UtcNow;
        task.Update(task.ContentId, task.Title, task.Notes, task.AssigneeId, task.DueDate, now, p);
        db.Publish(WikiEventTypes.TaskUpdated, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new TaskBulkItemResult(id, true, null, null);
    }

    private static Task<TaskBulkItemResult> MapAsync(Result<TaskDto> result, Guid id) =>
        Task.FromResult(result.IsSuccess
            ? new TaskBulkItemResult(id, true, null, null)
            : new TaskBulkItemResult(id, false, result.Error!.Code, result.Error.Message));
}