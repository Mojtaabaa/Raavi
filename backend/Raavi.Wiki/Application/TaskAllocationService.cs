using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskEstimateAllocationDto(Guid UserId, string? UserName, string RoleSnapshot, int AllocatedMinutes, int Revision, DateTimeOffset UpdatedAt);

public sealed record TaskEstimateAllocationWrite(Guid UserId, int AllocatedMinutes);

public sealed class TaskAllocationService(WikiDbContext db, TaskService tasks, IPrincipalDirectory directory, ICurrentUser current, IClock clock)
{
    public static readonly Error UserInvalid = new("task.allocation_user_invalid", "That user is not assigned on this task.", ErrorKind.Validation);
    public static readonly Error ExceedsEstimate = new("task.allocation_exceeds_estimate", "Allocated minutes exceed the original estimate.", ErrorKind.Validation);
    public static readonly Error NoEstimate = new("task.allocation_no_estimate", "Set an original estimate before allocating work.", ErrorKind.Validation);
    public static readonly Error Observer = new("task.allocation_observer", "Observers cannot receive estimate allocation.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskEstimateAllocationDto>>> ListAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(loaded.Error!);
        }

        var rows = await db.TaskEstimateAllocations.AsNoTracking()
            .Where(a => a.TaskId == taskId)
            .OrderBy(a => a.UserId)
            .ToListAsync(ct).ConfigureAwait(false);
        var names = await directory.GetUserNamesAsync(rows.Select(r => r.UserId).Distinct().ToArray(), ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Success(rows.ConvertAll(r =>
            new TaskEstimateAllocationDto(r.UserId, names.GetValueOrDefault(r.UserId), r.RoleSnapshot, r.AllocatedMinutes, r.Revision, r.UpdatedAt)));
    }

    public async Task<Result<IReadOnlyList<TaskEstimateAllocationDto>>> ReplaceAsync(Guid taskId, int expectedRevision, IReadOnlyList<TaskEstimateAllocationWrite>? body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(loaded.Error!);
        }

        var (task, _) = loaded.Value;
        if (task.Revision != expectedRevision)
        {
            return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(ETags.PreconditionFailed);
        }

        var original = task.OriginalEstimateMinutes;
        if (original is null or 0)
        {
            if (body.Any(b => b.AllocatedMinutes > 0))
            {
                return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(NoEstimate);
            }

            await ClearAllocationsAsync(taskId, ct).ConfigureAwait(false);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return await ListAsync(taskId, ct).ConfigureAwait(false);
        }

        var assignees = await db.TaskAssignees.AsNoTracking()
            .Where(a => a.TaskId == taskId && a.RemovedAt == null)
            .ToListAsync(ct).ConfigureAwait(false);
        var activeRoles = assignees.ToDictionary(a => a.UserId, a => a.Role);
        if (activeRoles.Count == 0 && task.AssigneeId is { } legacy)
        {
            activeRoles[legacy] = TaskAssigneeRoles.Responsible;
        }
        var byUser = new Dictionary<Guid, int>();
        foreach (var line in body)
        {
            if (line.AllocatedMinutes == 0)
            {
                continue;
            }

            if (!activeRoles.TryGetValue(line.UserId, out var role))
            {
                return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(UserInvalid);
            }

            if (string.Equals(role, TaskAssigneeRoles.Observer, StringComparison.Ordinal))
            {
                return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(Observer);
            }

            byUser[line.UserId] = checked(byUser.GetValueOrDefault(line.UserId) + line.AllocatedMinutes);
        }

        var sum = byUser.Values.Sum();
        if (sum > original)
        {
            return Result<IReadOnlyList<TaskEstimateAllocationDto>>.Failure(ExceedsEstimate);
        }

        var now = clock.UtcNow;
        var existing = await db.TaskEstimateAllocations.Where(a => a.TaskId == taskId).ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in existing.Where(e => !byUser.ContainsKey(e.UserId)).ToList())
        {
            db.TaskEstimateAllocations.Remove(row);
        }

        foreach (var (userId, minutes) in byUser)
        {
            var role = activeRoles[userId];
            var hit = existing.FirstOrDefault(e => e.UserId == userId);
            if (hit is null)
            {
                db.TaskEstimateAllocations.Add(TaskEstimateAllocation.Create(taskId, userId, role, minutes, current.UserId, now));
            }
            else
            {
                hit.SetAllocatedMinutes(minutes, current.UserId, now);
            }
        }

        var tracked = await db.WorkTasks.FirstAsync(t => t.Id == taskId, ct).ConfigureAwait(false);
        tracked.MarkAllocationChanged(now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await ListAsync(taskId, ct).ConfigureAwait(false);
    }

    public static async Task EnsureOriginalSupportsAllocationsAsync(WikiDbContext db, Guid taskId, int? newOriginal, CancellationToken ct)
    {
        if (newOriginal is null)
        {
            return;
        }

        var sum = await db.TaskEstimateAllocations.AsNoTracking()
            .Where(a => a.TaskId == taskId)
            .SumAsync(a => (int?)a.AllocatedMinutes, ct).ConfigureAwait(false) ?? 0;
        if (sum > newOriginal)
        {
            throw new DomainException(ExceedsEstimate.Code, ExceedsEstimate.Message);
        }
    }

    public static async Task RemoveAllocationsForUsersAsync(WikiDbContext db, Guid taskId, IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.ToHashSet();
        if (ids.Count == 0)
        {
            return;
        }

        var rows = await db.TaskEstimateAllocations.Where(a => a.TaskId == taskId && ids.Contains(a.UserId)).ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            db.TaskEstimateAllocations.Remove(row);
        }
    }

    private async Task ClearAllocationsAsync(Guid taskId, CancellationToken ct)
    {
        var rows = await db.TaskEstimateAllocations.Where(a => a.TaskId == taskId).ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            db.TaskEstimateAllocations.Remove(row);
        }
    }
}