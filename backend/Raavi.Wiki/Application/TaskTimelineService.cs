using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskTimelineItemDto(
    Guid Id, string Title, string? StartDate, string? DueDate, byte? ProgressPercent, Guid? ParentTaskId,
    string Status, TaskWorkflowStatusDto? WorkflowStatus, bool CanEdit, int OpenChildCount);

public sealed record TaskTimelineNodeDto(TaskTimelineItemDto Item, IReadOnlyList<TaskTimelineNodeDto> Children);

public sealed record TaskTimelineDependencyDto(Guid Id, Guid PredecessorTaskId, Guid SuccessorTaskId, string Type);

public sealed record TaskTimelineDto(
    string From, string To, IReadOnlyList<TaskTimelineNodeDto> Roots, IReadOnlyList<TaskTimelineItemDto> Undated,
    IReadOnlyList<TaskTimelineDependencyDto> Dependencies);

public sealed class TaskTimelineService(
    WikiDbContext db,
    SpaceService spaces,
    TaskWorkflowService workflows,
    TaskVisibilityService taskVisibility,
    ICurrentUser current)
{
    public const int MaxWindowDays = 400;

    public static readonly Error WindowInvalid = new("task.timeline_window_invalid", "The timeline window is not valid.", ErrorKind.Validation);

    public async Task<Result<TaskTimelineDto>> GetAsync(
        string spaceKey,
        DateOnly from,
        DateOnly to,
        string? status,
        CancellationToken ct,
        Guid? rootTaskId = null,
        bool includeArchived = false)
    {
        if (to < from || to.DayNumber - from.DayNumber > MaxWindowDays)
        {
            return Result<TaskTimelineDto>.Failure(WindowInvalid);
        }

        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskTimelineDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var query = taskVisibility.ApplyViewFilter(
            db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == space.Space.Id),
            current.UserId);
        if (!includeArchived)
        {
            query = query.Where(t => t.ArchivedAt == null);
        }

        if (Enum.TryParse<WorkTaskStatus>(status, true, out var lifecycle))
        {
            query = query.Where(t => t.Status == lifecycle);
        }

        if (rootTaskId is { } root)
        {
            if (!await query.AnyAsync(t => t.Id == root, ct).ConfigureAwait(false))
            {
                return Result<TaskTimelineDto>.Failure(TaskService.NotFound);
            }

            var subtree = await LoadSubtreeIdsAsync(query, root, ct).ConfigureAwait(false);
            query = query.Where(t => subtree.Contains(t.Id));
        }

        var tasks = await query.Take(TaskService.MaxListed).ToListAsync(ct).ConfigureAwait(false);
        if (tasks.Count == 0)
        {
            return Result<TaskTimelineDto>.Success(new TaskTimelineDto(
                from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                [], [], []));
        }

        var byId = tasks.ToDictionary(t => t.Id);
        var overlapIds = new HashSet<Guid>();
        var undated = new List<WorkTask>();
        foreach (var t in tasks)
        {
            if (IsUndated(t))
            {
                undated.Add(t);
                continue;
            }

            if (Overlaps(t, from, to))
            {
                overlapIds.Add(t.Id);
            }
        }

        var included = new HashSet<Guid>(overlapIds);
        foreach (var id in overlapIds)
        {
            WalkAncestors(id, byId, included);
        }

        foreach (var t in undated)
        {
            included.Add(t.Id);
            WalkAncestors(t.Id, byId, included);
        }

        var forest = included.Select(id => byId[id]).ToList();
        var statusIds = forest.Select(t => t.StatusId).OfType<Guid>().Distinct().ToList();
        var statusMap = await workflows.LoadStatusDtosAsync(statusIds, ct).ConfigureAwait(false);
        var openChildren = await db.WorkTasks.AsNoTracking()
            .Where(c => c.ParentTaskId != null && included.Contains(c.ParentTaskId.Value) && c.ArchivedAt == null && c.Status == WorkTaskStatus.Open)
            .GroupBy(c => c.ParentTaskId!.Value)
            .Select(g => new { ParentId = g.Key, Open = g.Count() })
            .ToDictionaryAsync(x => x.ParentId, x => x.Open, ct).ConfigureAwait(false);

        var canEdit = space.CanWrite(PermissionAction.Edit);
        var itemMap = forest.ToDictionary(
            t => t.Id,
            t => ToItem(t, statusMap, openChildren, canEdit));

        var childMap = forest.Where(t => t.ParentTaskId is not null && included.Contains(t.ParentTaskId.Value))
            .GroupBy(t => t.ParentTaskId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).OrderBy(x => byId[x].Title, StringComparer.OrdinalIgnoreCase).ToList());

        var roots = forest.Where(t => t.ParentTaskId is null || !included.Contains(t.ParentTaskId.Value))
            .OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
            .Select(t => BuildNode(t.Id, itemMap, childMap))
            .ToList();

        var undatedDtos = undated.Where(t => included.Contains(t.Id))
            .OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
            .Select(t => itemMap[t.Id])
            .ToList();

        var taskIds = included.ToList();
        var deps = await db.TaskDependencies.AsNoTracking()
            .Where(d => taskIds.Contains(d.PredecessorTaskId) && taskIds.Contains(d.SuccessorTaskId))
            .Select(d => new TaskTimelineDependencyDto(d.Id, d.PredecessorTaskId, d.SuccessorTaskId, d.Type))
            .ToListAsync(ct).ConfigureAwait(false);

        return Result<TaskTimelineDto>.Success(new TaskTimelineDto(
            from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            roots, undatedDtos, deps));
    }

    private static async Task<HashSet<Guid>> LoadSubtreeIdsAsync(IQueryable<WorkTask> scope, Guid root, CancellationToken ct)
    {
        var rows = await scope.Select(t => new { t.Id, t.ParentTaskId }).ToListAsync(ct).ConfigureAwait(false);
        var children = rows.Where(t => t.ParentTaskId is not null).GroupBy(t => t.ParentTaskId!.Value).ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());
        var set = new HashSet<Guid> { root };
        var queue = new Queue<Guid>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!children.TryGetValue(id, out var kids))
            {
                continue;
            }

            foreach (var kid in kids)
            {
                if (set.Add(kid))
                {
                    queue.Enqueue(kid);
                }
            }
        }

        return set;
    }

    private static bool IsUndated(WorkTask t) => t.StartDate is null && t.DueDate is null;

    private static bool Overlaps(WorkTask t, DateOnly from, DateOnly to)
    {
        var start = t.StartDate ?? t.DueDate;
        var end = t.DueDate ?? t.StartDate;
        if (start is null || end is null)
        {
            return false;
        }

        return start.Value <= to && end.Value >= from;
    }

    private static void WalkAncestors(Guid id, Dictionary<Guid, WorkTask> byId, HashSet<Guid> included)
    {
        var walk = byId.GetValueOrDefault(id)?.ParentTaskId;
        while (walk is { } parent && byId.ContainsKey(parent))
        {
            if (!included.Add(parent))
            {
                break;
            }

            walk = byId[parent].ParentTaskId;
        }
    }

    private static TaskTimelineNodeDto BuildNode(Guid id, IReadOnlyDictionary<Guid, TaskTimelineItemDto> items, IReadOnlyDictionary<Guid, List<Guid>> children)
    {
        var kids = children.GetValueOrDefault(id) ?? [];
        var childNodes = kids.ConvertAll(cid => BuildNode(cid, items, children));
        return new TaskTimelineNodeDto(items[id], childNodes);
    }

    private static TaskTimelineItemDto ToItem(
        WorkTask t,
        IReadOnlyDictionary<Guid, TaskWorkflowStatusDto> statusMap,
        IReadOnlyDictionary<Guid, int> openChildren,
        bool canEdit) =>
        new(
            t.Id, t.Title,
            t.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            t.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            t.ProgressPercent, t.ParentTaskId, t.Status.ToString(),
            t.StatusId is { } sid ? statusMap.GetValueOrDefault(sid) : null,
            canEdit, openChildren.GetValueOrDefault(t.Id));
}