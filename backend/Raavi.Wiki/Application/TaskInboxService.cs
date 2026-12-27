using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskInboxExternalDto(
    Guid LinkId,
    Guid TaskId,
    string? TaskTitle,
    string IssueKey,
    string? Summary,
    string? Status,
    string? IssueUrl,
    string ConnectorName,
    bool IsDone);

public sealed record TaskInboxItemDto(string SourceKind, TaskDto? Task, TaskInboxExternalDto? External);

/// <summary>Unified native + linked Jira rows for list views (Stage D5).</summary>
public sealed class TaskInboxService(
    WikiDbContext db,
    SpaceService spaces,
    TaskService tasks,
    ITaskExternalListReader externals)
{
    public static readonly Error SourceKindInvalid = new("task.source_kind_invalid", "sourceKind must be Native, Jira, or All.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskInboxItemDto>>> ListSpaceAsync(
        string spaceKey,
        string? status,
        string? sourceKind,
        CancellationToken ct,
        bool includeArchived = false)
    {
        if (!TryParseSourceKind(sourceKind, out var kind))
        {
            return Result<IReadOnlyList<TaskInboxItemDto>>.Failure(SourceKindInvalid);
        }

        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<IReadOnlyList<TaskInboxItemDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        var items = new List<TaskInboxItemDto>();
        if (kind is SourceFilter.Native or SourceFilter.All)
        {
            var native = await tasks.ListAsync(spaceKey, status, null, ct, includeArchived: includeArchived).ConfigureAwait(false);
            if (!native.IsSuccess)
            {
                return Result<IReadOnlyList<TaskInboxItemDto>>.Failure(native.Error!);
            }

            foreach (var t in native.Value!.Items)
            {
                items.Add(new TaskInboxItemDto("Native", t, null));
            }
        }

        if (kind is SourceFilter.Jira or SourceFilter.All)
        {
            var rows = await externals.ListForSpaceAsync(space.Space.Id, ct).ConfigureAwait(false);
            rows = await FilterExternalAsync(rows, status, includeArchived, ct).ConfigureAwait(false);
            var titles = await TitlesAsync([.. rows.Select(r => r.TaskId).Distinct()], ct).ConfigureAwait(false);
            foreach (var row in rows)
            {
                items.Add(new TaskInboxItemDto("Jira", null, ToExternal(row, titles.GetValueOrDefault(row.TaskId))));
            }
        }

        return Result<IReadOnlyList<TaskInboxItemDto>>.Success(Sort(items));
    }

    public async Task<Result<IReadOnlyList<TaskInboxItemDto>>> MineAsync(string? status, string? sourceKind, CancellationToken ct)
    {
        if (!TryParseSourceKind(sourceKind, out var kind))
        {
            return Result<IReadOnlyList<TaskInboxItemDto>>.Failure(SourceKindInvalid);
        }

        var items = new List<TaskInboxItemDto>();
        IReadOnlyList<TaskDto> mine = [];
        if (kind is SourceFilter.Native or SourceFilter.All)
        {
            mine = await tasks.MineAsync(status, ct).ConfigureAwait(false);
            foreach (var t in mine)
            {
                items.Add(new TaskInboxItemDto("Native", t, null));
            }
        }

        if (kind is SourceFilter.Jira or SourceFilter.All)
        {
            var taskIds = kind == SourceFilter.Jira
                ? (await tasks.MineAsync(status: null, ct).ConfigureAwait(false)).Select(t => t.Id).ToList()
                : mine.Select(t => t.Id).ToList();
            var rows = await externals.ListForTaskIdsAsync(taskIds, ct).ConfigureAwait(false);
            rows = FilterExternalByStatus(rows, status);
            var titles = await TitlesAsync([.. rows.Select(r => r.TaskId).Distinct()], ct).ConfigureAwait(false);
            foreach (var row in rows)
            {
                items.Add(new TaskInboxItemDto("Jira", null, ToExternal(row, titles.GetValueOrDefault(row.TaskId))));
            }
        }

        return Result<IReadOnlyList<TaskInboxItemDto>>.Success(Sort(items));
    }

    private async Task<IReadOnlyList<TaskExternalInboxRow>> FilterExternalAsync(
        IReadOnlyList<TaskExternalInboxRow> rows,
        string? status,
        bool includeArchived,
        CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return rows;
        }

        var taskIds = rows.Select(r => r.TaskId).Distinct().ToList();
        var taskQuery = db.WorkTasks.AsNoTracking().Where(t => taskIds.Contains(t.Id));
        if (!includeArchived)
        {
            taskQuery = taskQuery.Where(t => t.ArchivedAt == null);
        }

        var allowed = (await taskQuery.Select(t => t.Id).ToListAsync(ct).ConfigureAwait(false)).ToHashSet();
        var filtered = rows.Where(r => allowed.Contains(r.TaskId)).ToList();
        return FilterExternalByStatus(filtered, status);
    }

    private static IReadOnlyList<TaskExternalInboxRow> FilterExternalByStatus(IReadOnlyList<TaskExternalInboxRow> rows, string? status)
    {
        if (string.IsNullOrWhiteSpace(status) || string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
        {
            return rows;
        }

        var wantDone = string.Equals(status, "Done", StringComparison.OrdinalIgnoreCase);
        return rows.Where(r => IsJiraDone(r.Status) == wantDone).ToList();
    }

    internal static bool IsJiraDone(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return false;
        }

        var s = status.AsSpan().Trim();
        return s.Contains("done", StringComparison.OrdinalIgnoreCase)
            || s.Contains("closed", StringComparison.OrdinalIgnoreCase)
            || s.Contains("resolved", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<Dictionary<Guid, string>> TitlesAsync(List<Guid> taskIds, CancellationToken ct)
    {
        if (taskIds.Count == 0)
        {
            return [];
        }

        return await db.WorkTasks.AsNoTracking()
            .Where(t => taskIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Title, ct).ConfigureAwait(false);
    }

    private static TaskInboxExternalDto ToExternal(TaskExternalInboxRow row, string? taskTitle) => new(
        row.LinkId, row.TaskId, taskTitle, row.IssueKey, row.Summary, row.Status, row.IssueUrl, row.ConnectorName, IsJiraDone(row.Status));

    private static List<TaskInboxItemDto> Sort(List<TaskInboxItemDto> items) =>
        items.OrderBy(i => SortKey(i), StringComparer.OrdinalIgnoreCase).ToList();

    private static string SortKey(TaskInboxItemDto item) =>
        item.Task?.Title ?? item.External?.Summary ?? item.External?.IssueKey ?? string.Empty;

    private enum SourceFilter { Native, Jira, All }

    private static bool TryParseSourceKind(string? raw, out SourceFilter kind)
    {
        kind = SourceFilter.Native;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        switch (raw.Trim().ToUpperInvariant())
        {
            case "NATIVE":
                kind = SourceFilter.Native;
                return true;
            case "JIRA":
                kind = SourceFilter.Jira;
                return true;
            case "ALL":
                kind = SourceFilter.All;
                return true;
            default:
                return false;
        }
    }
}