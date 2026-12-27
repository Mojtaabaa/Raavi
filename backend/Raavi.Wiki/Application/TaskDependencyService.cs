using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskDependencyDto(Guid Id, Guid PredecessorTaskId, Guid SuccessorTaskId, string Type, DateTimeOffset CreatedAt);

public sealed record TaskDependencyRequest(Guid PredecessorTaskId);

public sealed class TaskDependencyService(WikiDbContext db, TaskService tasks, ICurrentUser current, IClock clock)
{
    public static readonly Error NotFound = new("task.dependency_not_found", "Dependency not found.", ErrorKind.NotFound);
    public static readonly Error Invalid = new("task.dependency_invalid", "Those tasks cannot be linked.", ErrorKind.Validation);
    public static readonly Error Cycle = new("task.dependency_cycle", "That dependency would create a cycle.", ErrorKind.Validation);
    public static readonly Error Duplicate = new("task.dependency_duplicate", "That dependency already exists.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskDependencyDto>>> ListAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskDependencyDto>>.Failure(loaded.Error!);
        }

        var rows = await db.TaskDependencies.AsNoTracking()
            .Where(d => d.SuccessorTaskId == taskId || d.PredecessorTaskId == taskId)
            .OrderBy(d => d.CreatedAt)
            .Select(d => new TaskDependencyDto(d.Id, d.PredecessorTaskId, d.SuccessorTaskId, d.Type, d.CreatedAt))
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskDependencyDto>>.Success(rows);
    }

    public async Task<Result<TaskDependencyDto>> AddAsync(Guid successorTaskId, TaskDependencyRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await tasks.LoadForCollaborationAsync(successorTaskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskDependencyDto>.Failure(loaded.Error!);
        }

        var (successor, space) = loaded.Value;
        if (body.PredecessorTaskId == successorTaskId)
        {
            return Result<TaskDependencyDto>.Failure(Invalid);
        }

        var predecessor = await db.WorkTasks.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == body.PredecessorTaskId && t.SpaceId == successor.SpaceId && t.ArchivedAt == null, ct).ConfigureAwait(false);
        if (predecessor is null)
        {
            return Result<TaskDependencyDto>.Failure(Invalid);
        }

        if (await db.TaskDependencies.AsNoTracking().AnyAsync(
                d => d.PredecessorTaskId == body.PredecessorTaskId && d.SuccessorTaskId == successorTaskId, ct).ConfigureAwait(false))
        {
            return Result<TaskDependencyDto>.Failure(Duplicate);
        }

        var spaceTaskIds = await db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == successor.SpaceId).Select(t => t.Id).ToListAsync(ct).ConfigureAwait(false);
        var existing = await db.TaskDependencies.AsNoTracking()
            .Where(d => spaceTaskIds.Contains(d.PredecessorTaskId) && spaceTaskIds.Contains(d.SuccessorTaskId))
            .Select(d => new { d.PredecessorTaskId, d.SuccessorTaskId })
            .ToListAsync(ct).ConfigureAwait(false);
        var edgeSet = existing.ConvertAll(e => (e.PredecessorTaskId, e.SuccessorTaskId));
        if (WouldCycle(edgeSet, body.PredecessorTaskId, successorTaskId))
        {
            return Result<TaskDependencyDto>.Failure(Cycle);
        }

        var now = clock.UtcNow;
        var dep = TaskDependency.Create(body.PredecessorTaskId, successorTaskId, current.UserId, now);
        db.TaskDependencies.Add(dep);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskDependencyDto>.Success(new TaskDependencyDto(dep.Id, dep.PredecessorTaskId, dep.SuccessorTaskId, dep.Type, dep.CreatedAt));
    }

    public async Task<Result> RemoveAsync(Guid dependencyId, CancellationToken ct)
    {
        var dep = await db.TaskDependencies.FirstOrDefaultAsync(d => d.Id == dependencyId, ct).ConfigureAwait(false);
        if (dep is null)
        {
            return Result.Failure(NotFound);
        }

        var loaded = await tasks.LoadForCollaborationAsync(dep.SuccessorTaskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        db.TaskDependencies.Remove(dep);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    internal static bool WouldCycle(IReadOnlyList<(Guid Predecessor, Guid Successor)> edges, Guid newPred, Guid newSucc)
    {
        var adj = new Dictionary<Guid, List<Guid>>();
        void AddEdge(Guid from, Guid to)
        {
            if (!adj.TryGetValue(from, out var list))
            {
                list = [];
                adj[from] = list;
            }

            list.Add(to);
        }

        foreach (var (p, s) in edges)
        {
            AddEdge(p, s);
        }

        AddEdge(newPred, newSucc);
        var stack = new Stack<Guid>();
        var visited = new HashSet<Guid>();
        stack.Push(newSucc);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            if (n == newPred)
            {
                return true;
            }

            if (!visited.Add(n))
            {
                continue;
            }

            if (!adj.TryGetValue(n, out var next))
            {
                continue;
            }

            foreach (var t in next)
            {
                stack.Push(t);
            }
        }

        return false;
    }
}