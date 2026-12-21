using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Infrastructure.Http;
using System.Text;
using System.Text.Json;

namespace Raavi.Wiki.Application;

public sealed record TaskAnalyticsCountDto(string Key, string? Label, int Count);

public sealed record TaskAnalyticsSummaryDto(
    string SpaceKey,
    string SpaceName,
    bool IncludeArchived,
    int OpenCount,
    int DoneCount,
    int ArchivedCount,
    int OverdueCount,
    int SlaBreachedCount,
    int DueNext7Days,
    int CompletedLast30Days,
    int UnassignedOpenCount,
    IReadOnlyList<TaskAnalyticsCountDto> ByPriority,
    IReadOnlyList<TaskAnalyticsCountDto> ByWorkflowStatus,
    IReadOnlyList<TaskAnalyticsCountDto> ByCategory,
    IReadOnlyList<TaskAnalyticsCountDto> TopAssignees);

public sealed record TaskAnalyticsExport(string FileName, byte[] Data);

/// <summary>Space task metrics for dashboards and JSON export (Stage G).</summary>
public sealed class TaskAnalyticsService(
    WikiDbContext db,
    SpaceService spaces,
    IPrincipalDirectory directory,
    IClock clock,
    TaskVisibilityService taskVisibility,
    TaskPermissionService taskPermissions,
    ICurrentUser current)
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public async Task<Result<TaskAnalyticsSummaryDto>> GetSummaryAsync(string spaceKey, CancellationToken ct, bool includeArchived = false, Guid? categoryId = null)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskAnalyticsSummaryDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var spaceId = space.Space.Id;
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var in7 = today.AddDays(7);
        var since30 = clock.UtcNow.AddDays(-30);
        HashSet<Guid>? categoryFilter = null;
        if (categoryId is { } filterRoot)
        {
            categoryFilter = await CategorySubtreeIdsAsync(filterRoot, ct).ConfigureAwait(false);
            if (categoryFilter.Count == 0)
            {
                return Result<TaskAnalyticsSummaryDto>.Failure(TaskCategoryService.NotFound);
            }
        }

        var all = taskVisibility.ApplyViewFilter(
            db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == spaceId),
            current.UserId);
        if (categoryFilter is not null)
        {
            all = all.Where(t => t.PrimaryCategoryId != null && categoryFilter.Contains(t.PrimaryCategoryId.Value));
        }

        var active = includeArchived ? all : all.Where(t => t.ArchivedAt == null);

        var openCount = await active.CountAsync(t => t.Status == WorkTaskStatus.Open, ct).ConfigureAwait(false);
        var doneCount = await active.CountAsync(t => t.Status == WorkTaskStatus.Done, ct).ConfigureAwait(false);
        var archivedCount = await all.CountAsync(t => t.ArchivedAt != null, ct).ConfigureAwait(false);

        var openQ = active.Where(t => t.Status == WorkTaskStatus.Open);
        var overdueCount = await openQ.CountAsync(t => t.DueDate != null && t.DueDate < today, ct).ConfigureAwait(false);
        var slaBreachedCount = await openQ.CountAsync(t => t.SlaBreachedAt != null, ct).ConfigureAwait(false);
        var dueNext7 = await openQ.CountAsync(t => t.DueDate != null && t.DueDate >= today && t.DueDate <= in7, ct).ConfigureAwait(false);
        var completedLast30 = await active.CountAsync(t => t.Status == WorkTaskStatus.Done && t.CompletedAt != null && t.CompletedAt >= since30, ct).ConfigureAwait(false);

        var unassignedOpen = await openQ.CountAsync(
            t => t.AssigneeId == null && !db.TaskAssignees.AsNoTracking().Any(
                a => a.TaskId == t.Id && a.RemovedAt == null && a.Role == TaskAssigneeRoles.Responsible),
            ct).ConfigureAwait(false);

        var byPriority = await openQ
            .GroupBy(t => t.Priority)
            .Select(g => new { g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToListAsync(ct).ConfigureAwait(false);

        var statusRows = await (
            from t in openQ.Where(t => t.StatusId != null)
            join s in db.TaskWorkflowStatuses.AsNoTracking() on t.StatusId equals s.Id
            group t by new { s.Key, s.Name } into g
            select new { g.Key.Key, g.Key.Name, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToListAsync(ct).ConfigureAwait(false);

        var assigneeRows = await (
            from t in openQ
            where t.AssigneeId != null
            group t by t.AssigneeId into g
            select new { UserId = g.Key!.Value, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(12)
            .ToListAsync(ct).ConfigureAwait(false);

        var names = await directory.GetUserNamesAsync(assigneeRows.Select(a => a.UserId).ToList(), ct).ConfigureAwait(false);
        var topAssignees = assigneeRows
            .Select(a => new TaskAnalyticsCountDto(a.UserId.ToString(), names.GetValueOrDefault(a.UserId), a.Count))
            .ToList();

        var categoryRows = await (
            from t in openQ.Where(t => t.PrimaryCategoryId != null)
            group t by t.PrimaryCategoryId into g
            select new { CategoryId = g.Key!.Value, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(15)
            .ToListAsync(ct).ConfigureAwait(false);
        var catNames = categoryRows.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.TaskCategories.AsNoTracking()
                .Where(c => categoryRows.Select(r => r.CategoryId).Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, ct).ConfigureAwait(false);
        var byCategory = categoryRows
            .Select(c => new TaskAnalyticsCountDto(c.CategoryId.ToString(), catNames.GetValueOrDefault(c.CategoryId), c.Count))
            .ToList();

        return Result<TaskAnalyticsSummaryDto>.Success(new TaskAnalyticsSummaryDto(
            space.Space.Key,
            space.Space.Name,
            includeArchived,
            openCount,
            doneCount,
            archivedCount,
            overdueCount,
            slaBreachedCount,
            dueNext7,
            completedLast30,
            unassignedOpen,
            byPriority.Select(p => new TaskAnalyticsCountDto(p.Key.ToString(), p.Key.ToString(), p.Count)).ToList(),
            statusRows.Select(s => new TaskAnalyticsCountDto(s.Key, s.Name, s.Count)).ToList(),
            byCategory,
            topAssignees));
    }

    private async Task<HashSet<Guid>> CategorySubtreeIdsAsync(Guid rootId, CancellationToken ct)
    {
        var parent = await db.TaskCategories.AsNoTracking()
            .Select(c => new { c.Id, c.ParentCategoryId })
            .ToListAsync(ct).ConfigureAwait(false);
        var children = new Dictionary<Guid, List<Guid>>();
        foreach (var row in parent)
        {
            if (row.ParentCategoryId is not { } pid)
            {
                continue;
            }

            if (!children.TryGetValue(pid, out var list))
            {
                list = [];
                children[pid] = list;
            }

            list.Add(row.Id);
        }

        if (parent.All(p => p.Id != rootId))
        {
            return [];
        }

        var result = new HashSet<Guid> { rootId };
        var stack = new Stack<Guid>();
        stack.Push(rootId);
        while (stack.Count > 0)
        {
            var walk = stack.Pop();
            if (!children.TryGetValue(walk, out var kids))
            {
                continue;
            }

            foreach (var kid in kids)
            {
                if (result.Add(kid))
                {
                    stack.Push(kid);
                }
            }
        }

        return result;
    }

    public async Task<Result<TaskAnalyticsExport>> ExportJsonAsync(string spaceKey, CancellationToken ct, bool includeArchived = false, Guid? categoryId = null)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null || !space.CanView)
        {
            return Result<TaskAnalyticsExport>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!await taskPermissions.CanExportForSpaceAsync(space, ct).ConfigureAwait(false))
        {
            return Result<TaskAnalyticsExport>.Failure(WikiErrors.Forbidden);
        }

        var summary = await GetSummaryAsync(spaceKey, ct, includeArchived, categoryId).ConfigureAwait(false);
        if (!summary.IsSuccess)
        {
            return Result<TaskAnalyticsExport>.Failure(summary.Error!);
        }

        var json = JsonSerializer.Serialize(summary.Value, ExportJsonOptions);
        var file = $"tasks-analytics-{Raavi.Wiki.Domain.Space.NormalizeKey(spaceKey)}.json";
        return Result<TaskAnalyticsExport>.Success(new TaskAnalyticsExport(file, Encoding.UTF8.GetBytes(json)));
    }
}