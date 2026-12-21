using System.Globalization;
using System.Text;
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

public sealed record TaskRightsDto(bool CanEdit, bool CanComplete, bool CanReopen, bool CanDelete);

public sealed record TaskAssigneeDto(Guid UserId, string? Name, string Role, bool IsPrimary, DateTimeOffset? AssignedAt = null, DateTimeOffset? RemovedAt = null, Guid? AssignedBy = null, string? AssignedByName = null);

public sealed record TaskDto(
    Guid Id, int Number, string DisplayNumber, string Visibility, Guid? PrimaryCategoryId, IReadOnlyList<string> CategoryPath, string SpaceKey, string SpaceName, Guid? ContentId, string Title, string? Notes, string Status, string Priority,
    Guid? AssigneeId, string? AssigneeName, IReadOnlyList<TaskAssigneeDto> Assignees,
    string? DueDate, string? StartDate, Guid? ParentTaskId, int? OriginalEstimateMinutes, int? RemainingEstimateMinutes,
    int? ActualSpentMinutes, byte? ProgressPercent, bool BlockCompleteWhenOpenChildren, bool BlockCompleteWhenMandatoryIncomplete,
    int ChildCount, int OpenChildCount, int? ChecklistProgressPercent, int AttachmentCount,
    bool IsOverdue, DateTimeOffset? SlaResolveBy, DateTimeOffset? SlaBreachedAt, DateTimeOffset? CompletedAt, DateTimeOffset? ArchivedAt, DateTimeOffset CreatedAt, string? CreatedByName,
    int Revision, TaskWorkflowStatusDto? WorkflowStatus, TaskRightsDto Rights);

public sealed record TaskAssigneeWrite(Guid? UserId, string? Role, bool? IsPrimary);

public sealed record TaskRequest(
    string? Title,
    string? Notes,
    Guid? AssigneeId,
    DateOnly? DueDate,
    Guid? ContentId,
    string? Priority = null,
    DateOnly? StartDate = null,
    Guid? ParentTaskId = null,
    int? OriginalEstimateMinutes = null,
    int? RemainingEstimateMinutes = null,
    byte? ProgressPercent = null,
    bool? BlockCompleteWhenOpenChildren = null,
    bool? BlockCompleteWhenMandatoryIncomplete = null,
    IReadOnlyList<TaskAssigneeWrite>? Assignees = null,
    DateTimeOffset? SlaResolveBy = null,
    bool? ClearSlaResolveBy = null,
    Guid? PrimaryCategoryId = null,
    bool SetPrimaryCategory = false,
    string? Visibility = null,
    bool SetVisibility = false);

public sealed record TaskExport(string FileName, byte[] Data);

public sealed record TaskBoardColumnDto(TaskWorkflowStatusDto Status, int Total, IReadOnlyList<TaskDto> Items, string? NextCursor);

public sealed record TaskBoardDto(Guid WorkflowDefinitionId, int WorkflowVersion, IReadOnlyList<TaskBoardColumnDto> Columns);

public sealed record TaskListPageDto(IReadOnlyList<TaskDto> Items, string? NextCursor, int Limit);

/// <summary>Space tasks (ADR-026 + ADR-056): multi-assignee dual-read with AssigneeId, archive, outbox.</summary>
public sealed class TaskService(
    WikiDbContext db,
    SpaceService spaces,
    PageService pages,
    WikiAuthorizer authz,
    IPrincipalDirectory directory,
    ICurrentUser current,
    IClock clock,
    TaskWorkflowService workflows,
    TaskTransitionService transitions,
    TaskCategoryAssignmentService categoryAssignment,
    TaskPermissionService taskPermissions,
    TaskNumberService taskNumbers,
    TaskVisibilityService taskVisibility)
{
    public const int MaxListed = 500;

    public const int BoardColumnCap = 50;

    public static readonly Error NotFound = new("task.not_found", "Task not found.", ErrorKind.NotFound);
    public static readonly Error AssigneeInvalid = new("task.assignee_invalid", "The assignee is not a member of this workspace.", ErrorKind.Validation);
    public static readonly Error AssigneeNoAccess = new("task.assignee_no_access", "The assignee cannot view this space.", ErrorKind.Validation);
    public static readonly Error ContentInvalid = new("task.content_invalid", "The page must belong to the same space.", ErrorKind.Validation);
    public static readonly Error ParentInvalid = new("task.parent_invalid", "The parent task is not valid.", ErrorKind.Validation);
    public static readonly Error PriorityInvalid = new("task.priority_invalid", "Priority is not valid.", ErrorKind.Validation);
    public static readonly Error ProgressInvalid = new("task.progress_invalid", "Progress must be between 0 and 100.", ErrorKind.Validation);
    public static readonly Error OpenChildren = new("task.open_children", "Complete all open child tasks first, or turn off blocking.", ErrorKind.Conflict);
    public static readonly Error MultipleResponsible = new("task.multiple_responsible", "A task may have at most one Responsible.", ErrorKind.Validation);
    public static readonly Error AssigneeConflict = new("task.assignee_conflict", "Assignment could not be saved because of a concurrent change.", ErrorKind.Conflict);
    public static readonly Error MandatoryIncomplete = new("task.mandatory_incomplete", "Complete all required checklist items first, or turn off blocking.", ErrorKind.Conflict);
    public static readonly Error HasChildren = new("task.has_children", "Remove or reparent child tasks before deleting this task.", ErrorKind.Conflict);
    public static readonly Error ParentTooDeep = new("task.parent_too_deep", $"Task hierarchy cannot exceed {WorkTask.MaxParentDepth} levels.", ErrorKind.Validation);
    public static readonly Error VisibilityInvalid = new("task.visibility_invalid", "Task visibility is not valid.", ErrorKind.Validation);

    public async Task<Result<TaskListPageDto>> ListAsync(
        string spaceKey,
        string? status,
        Guid? assigneeId,
        CancellationToken ct,
        bool includeArchived = false,
        Guid? after = null,
        int? limit = null,
        Guid? categoryId = null)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskListPageDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var take = Math.Clamp(limit ?? MaxListed, 1, MaxListed);
        var query = db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == space.Space.Id);
        if (!includeArchived)
        {
            query = query.Where(t => t.ArchivedAt == null);
        }

        query = Filter(query, status);
        query = taskVisibility.ApplyViewFilter(query, current.UserId);
        if (categoryId is { } catFilter)
        {
            var subtree = await categoryAssignment.CollectSubtreeCategoryIdsAsync(catFilter, ct).ConfigureAwait(false);
            if (subtree.Count == 0)
            {
                return Result<TaskListPageDto>.Failure(TaskCategoryService.NotFound);
            }

            query = query.Where(t => t.PrimaryCategoryId != null && subtree.Contains(t.PrimaryCategoryId.Value));
        }

        if (assigneeId is { } a)
        {
            var assignedIds = db.TaskAssignees.AsNoTracking()
                .Where(x => x.UserId == a && x.RemovedAt == null)
                .Select(x => x.TaskId);
            query = query.Where(t => t.AssigneeId == a || assignedIds.Contains(t.Id));
        }

        if (after is { } cursorId)
        {
            var anchor = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == cursorId && t.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
            if (anchor is null)
            {
                return Result<TaskListPageDto>.Failure(NotFound);
            }

            query = AfterCursor(query, anchor);
        }

        var rows = await Order(query).Take(take + 1).ToListAsync(ct).ConfigureAwait(false);
        string? next = null;
        if (rows.Count > take)
        {
            rows = rows.Take(take).ToList();
            next = rows[^1].Id.ToString();
        }

        rows = await BackfillAndRefreshAsync(rows, ct).ConfigureAwait(false);
        var items = await ToDtosAsync(rows, new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false);
        return Result<TaskListPageDto>.Success(new TaskListPageDto(items, next, take));
    }

    /// <summary>Tasks whose primary <see cref="WorkTask.ContentId"/> is the page (Stage D).</summary>
    public async Task<Result<IReadOnlyList<TaskDto>>> ListForContentAsync(
        Guid contentId,
        string? status,
        CancellationToken ct,
        bool includeArchived = false)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskDto>>.Failure(loaded.Error!);
        }

        var spaceId = loaded.Value.Node.SpaceId;
        var query = db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == spaceId
            && (t.ContentId == contentId
                || db.TaskContentLinks.Any(l => l.TaskId == t.Id && l.ContentId == contentId)));
        if (!includeArchived)
        {
            query = query.Where(t => t.ArchivedAt == null);
        }

        query = Filter(query, status);
        query = taskVisibility.ApplyViewFilter(query, current.UserId);
        var rows = await Order(query).Take(MaxListed).ToListAsync(ct).ConfigureAwait(false);
        rows = await BackfillAndRefreshAsync(rows, ct).ConfigureAwait(false);
        var items = await ToDtosAsync(rows, new Dictionary<Guid, SpaceRights> { [spaceId] = loaded.Value.Space }, ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskDto>>.Success(items);
    }

    public async Task<Result<TaskBoardDto>> GetBoardAsync(
        string spaceKey,
        string? status,
        Guid? assigneeId,
        string? priority,
        DateOnly? dueBefore,
        DateOnly? dueAfter,
        string? q,
        CancellationToken ct,
        bool includeArchived = false,
        Guid? categoryId = null)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskBoardDto>.Failure(WikiErrors.SpaceNotFound);
        }

        WorkTaskPriority? priorityFilter = null;
        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (!TryParsePriority(priority, out var parsed) || parsed is null)
            {
                return Result<TaskBoardDto>.Failure(PriorityInvalid);
            }

            priorityFilter = parsed;
        }

        var graph = await workflows.GetDefaultForSpaceAsync(spaceKey, ct).ConfigureAwait(false);
        if (graph is null)
        {
            return Result<TaskBoardDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var versionIds = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == graph.DefinitionId)
            .Select(v => v.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var allStatusRows = await db.TaskWorkflowStatuses.AsNoTracking()
            .Where(s => versionIds.Contains(s.VersionId))
            .Select(s => new { s.Id, s.Key })
            .ToListAsync(ct).ConfigureAwait(false);
        var idsByKey = allStatusRows
            .GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToHashSet(), StringComparer.OrdinalIgnoreCase);

        var query = db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == space.Space.Id);
        if (!includeArchived)
        {
            query = query.Where(t => t.ArchivedAt == null);
        }

        query = Filter(query, status);
        query = taskVisibility.ApplyViewFilter(query, current.UserId);
        if (categoryId is { } boardCategory)
        {
            var subtree = await categoryAssignment.CollectSubtreeCategoryIdsAsync(boardCategory, ct).ConfigureAwait(false);
            if (subtree.Count == 0)
            {
                return Result<TaskBoardDto>.Failure(TaskCategoryService.NotFound);
            }

            query = query.Where(t => t.PrimaryCategoryId != null && subtree.Contains(t.PrimaryCategoryId.Value));
        }

        if (assigneeId is { } a)
        {
            var assignedIds = db.TaskAssignees.AsNoTracking()
                .Where(x => x.UserId == a && x.RemovedAt == null)
                .Select(x => x.TaskId);
            query = query.Where(t => t.AssigneeId == a || assignedIds.Contains(t.Id));
        }

        if (priorityFilter is { } pri)
        {
            query = query.Where(t => t.Priority == pri);
        }

        if (dueBefore is { } before)
        {
            query = query.Where(t => t.DueDate != null && t.DueDate <= before);
        }

        if (dueAfter is { } after)
        {
            query = query.Where(t => t.DueDate != null && t.DueDate >= after);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var needle = q.Trim();
            query = query.Where(t => t.Title.Contains(needle));
        }

        var columnRows = new List<(TaskWorkflowStatusDto Status, int Total, List<WorkTask> Rows)>(graph.Statuses.Count);
        foreach (var col in graph.Statuses)
        {
            var statusIds = idsByKey.GetValueOrDefault(col.Key) ?? new HashSet<Guid> { col.Id };
            var colQuery = query.Where(t => t.StatusId != null && statusIds.Contains(t.StatusId.Value));
            var total = await colQuery.CountAsync(ct).ConfigureAwait(false);
            var rows = await Order(colQuery).Take(BoardColumnCap).ToListAsync(ct).ConfigureAwait(false);
            columnRows.Add((col, total, rows));
        }

        var merged = columnRows.SelectMany(c => c.Rows).DistinctBy(t => t.Id).ToList();
        merged = await BackfillAndRefreshAsync(merged, ct).ConfigureAwait(false);
        var rights = new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space };
        var dtos = await ToDtosAsync(merged, rights, ct).ConfigureAwait(false);
        var dtoById = dtos.ToDictionary(d => d.Id);

        var columns = new List<TaskBoardColumnDto>(columnRows.Count);
        foreach (var (statusDto, total, rows) in columnRows)
        {
            var items = rows.ConvertAll(r => dtoById[r.Id]);
            var next = total > items.Count && items.Count > 0 ? items[^1].Id.ToString() : null;
            columns.Add(new TaskBoardColumnDto(statusDto, total, items, next));
        }

        return Result<TaskBoardDto>.Success(new TaskBoardDto(graph.DefinitionId, graph.Version, columns));
    }

    public async Task<Result<TaskBoardColumnDto>> GetBoardColumnPageAsync(
        string spaceKey,
        Guid statusId,
        Guid? cursor,
        string? status,
        Guid? assigneeId,
        string? priority,
        DateOnly? dueBefore,
        DateOnly? dueAfter,
        string? q,
        CancellationToken ct,
        bool includeArchived = false,
        Guid? categoryId = null)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskBoardColumnDto>.Failure(WikiErrors.SpaceNotFound);
        }

        WorkTaskPriority? priorityFilter = null;
        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (!TryParsePriority(priority, out var parsed) || parsed is null)
            {
                return Result<TaskBoardColumnDto>.Failure(PriorityInvalid);
            }

            priorityFilter = parsed;
        }

        var statusRow = await db.TaskWorkflowStatuses.AsNoTracking().FirstOrDefaultAsync(s => s.Id == statusId, ct).ConfigureAwait(false);
        if (statusRow is null)
        {
            return Result<TaskBoardColumnDto>.Failure(NotFound);
        }

        var versionRow = await db.TaskWorkflowVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == statusRow.VersionId, ct).ConfigureAwait(false);
        if (versionRow is null)
        {
            return Result<TaskBoardColumnDto>.Failure(NotFound);
        }

        var versionIds = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == versionRow.DefinitionId)
            .Select(v => v.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var statusIds = await db.TaskWorkflowStatuses.AsNoTracking()
            .Where(s => versionIds.Contains(s.VersionId) && s.Key == statusRow.Key)
            .Select(s => s.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        if (statusIds.Count == 0)
        {
            statusIds = [statusId];
        }

        var query = db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == space.Space.Id);
        if (!includeArchived)
        {
            query = query.Where(t => t.ArchivedAt == null);
        }

        query = Filter(query, status);
        query = taskVisibility.ApplyViewFilter(query, current.UserId);
        if (categoryId is { } boardCategory)
        {
            var subtree = await categoryAssignment.CollectSubtreeCategoryIdsAsync(boardCategory, ct).ConfigureAwait(false);
            if (subtree.Count == 0)
            {
                return Result<TaskBoardColumnDto>.Failure(TaskCategoryService.NotFound);
            }

            query = query.Where(t => t.PrimaryCategoryId != null && subtree.Contains(t.PrimaryCategoryId.Value));
        }

        if (assigneeId is { } a)
        {
            var assignedIds = db.TaskAssignees.AsNoTracking()
                .Where(x => x.UserId == a && x.RemovedAt == null)
                .Select(x => x.TaskId);
            query = query.Where(t => t.AssigneeId == a || assignedIds.Contains(t.Id));
        }

        if (priorityFilter is { } pri)
        {
            query = query.Where(t => t.Priority == pri);
        }

        if (dueBefore is { } before)
        {
            query = query.Where(t => t.DueDate != null && t.DueDate <= before);
        }

        if (dueAfter is { } after)
        {
            query = query.Where(t => t.DueDate != null && t.DueDate >= after);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var needle = q.Trim();
            query = query.Where(t => t.Title.Contains(needle));
        }

        var colQuery = query.Where(t => t.StatusId != null && statusIds.Contains(t.StatusId.Value));
        var total = await colQuery.CountAsync(ct).ConfigureAwait(false);
        if (cursor is { } cursorId)
        {
            var anchor = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == cursorId && t.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
            if (anchor is null)
            {
                return Result<TaskBoardColumnDto>.Failure(NotFound);
            }

            colQuery = AfterCursor(colQuery, anchor);
        }

        var take = BoardColumnCap + 1;
        var rows = await Order(colQuery).Take(take).ToListAsync(ct).ConfigureAwait(false);
        string? next = null;
        if (rows.Count > BoardColumnCap)
        {
            rows = rows.Take(BoardColumnCap).ToList();
            next = rows[^1].Id.ToString();
        }

        rows = await BackfillAndRefreshAsync(rows, ct).ConfigureAwait(false);
        var rights = new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space };
        var items = await ToDtosAsync(rows, rights, ct).ConfigureAwait(false);
        var graph = await workflows.GetDefaultForSpaceAsync(spaceKey, ct).ConfigureAwait(false);
        var statusDto = graph?.Statuses.FirstOrDefault(s => s.Id == statusId)
            ?? graph?.Statuses.FirstOrDefault(s => string.Equals(s.Key, statusRow.Key, StringComparison.OrdinalIgnoreCase))
            ?? new TaskWorkflowStatusDto(statusRow.Id, statusRow.Key, statusRow.Name, statusRow.Category, statusRow.Color);
        return Result<TaskBoardColumnDto>.Success(new TaskBoardColumnDto(statusDto, total, items, next));
    }

    public async Task<IReadOnlyList<TaskDto>> MineAsync(string? status, CancellationToken ct)
    {
        var me = current.UserId;
        var viewable = (await authz.ViewableSpaceIdsAsync(ct).ConfigureAwait(false)).ToList();
        var grants = await taskPermissions.GetGrantsAsync(ct).ConfigureAwait(false);
        var tenantWideView = grants.IsTenantAdministrator || grants.TenantPermissions.Contains(TaskPermissions.View);
        var viewCategoryIds = await taskPermissions.GetViewScopedCategoryIdsAsync(ct).ConfigureAwait(false);
        var assignedIds = db.TaskAssignees.AsNoTracking()
            .Where(x => x.UserId == me && x.RemovedAt == null)
            .Select(x => x.TaskId);
        var query = Filter(
            taskVisibility.ApplyViewFilter(
                db.WorkTasks.AsNoTracking().Where(t =>
                    t.ArchivedAt == null
                    && viewable.Contains(t.SpaceId)
                    && (t.AssigneeId == me
                        || assignedIds.Contains(t.Id)
                        || tenantWideView
                        || (t.PrimaryCategoryId != null && viewCategoryIds.Contains(t.PrimaryCategoryId.Value)))),
                me),
            status);
        var rows = await Order(query).Take(MaxListed).ToListAsync(ct).ConfigureAwait(false);
        rows = await BackfillAndRefreshAsync(rows, ct).ConfigureAwait(false);
        var rights = new Dictionary<Guid, SpaceRights>();
        foreach (var spaceRow in await db.Spaces.AsNoTracking().Where(s => rows.Select(r => r.SpaceId).Contains(s.Id)).ToListAsync(ct).ConfigureAwait(false))
        {
            rights[spaceRow.Id] = await authz.GetSpaceRightsAsync(spaceRow, ct).ConfigureAwait(false);
        }

        return await ToDtosAsync(rows, rights, ct).ConfigureAwait(false);
    }

    public async Task<Result<TaskDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        await workflows.EnsureTaskWorkflowAsync(task, ct).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskDto>.Success((await ToDtosAsync([task], new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false))[0]);
    }

    public async Task<Result<TaskDto>> CreateAsync(string spaceKey, TaskRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!await taskPermissions.CanCreateInSpaceAsync(space, request.PrimaryCategoryId, ct).ConfigureAwait(false))
        {
            return Result<TaskDto>.Failure(space.Space.Status == SpaceStatus.Archived ? WikiErrors.SpaceArchived : WikiErrors.Forbidden);
        }

        if (!TryParsePriority(request.Priority, out var priority))
        {
            return Result<TaskDto>.Failure(PriorityInvalid);
        }

        WorkTaskPriority? effectivePriority = priority;
        if (string.IsNullOrWhiteSpace(request.Priority) && request.PrimaryCategoryId is { } catForPriority)
        {
            var catRow = await db.TaskCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == catForPriority, ct).ConfigureAwait(false);
            if (catRow?.DefaultPriority is { } catPriority)
            {
                effectivePriority = catPriority;
            }
        }

        var check = await ValidateAsync(space, request, excludeTaskId: null, ct).ConfigureAwait(false);
        if (check is not null)
        {
            return Result<TaskDto>.Failure(check);
        }

        var assigneeId = request.AssigneeId;
        if (request.PrimaryCategoryId is { } primaryCategoryId)
        {
            if (request.Assignees is null)
            {
                var (resolved, catErr) = await categoryAssignment.ResolveForCreateAsync(space, primaryCategoryId, assigneeId, ct).ConfigureAwait(false);
                if (catErr is not null)
                {
                    return Result<TaskDto>.Failure(catErr);
                }

                assigneeId = resolved;
            }
            else if (await categoryAssignment.ValidateCategoryForTaskAsync(primaryCategoryId, ct).ConfigureAwait(false) is { } categoryError)
            {
                return Result<TaskDto>.Failure(categoryError);
            }
        }

        var now = clock.UtcNow;
        try
        {
            var snap = await workflows.EnsureSpaceDefaultAsync(space.Space.Id, ct).ConfigureAwait(false);
            if (request.PrimaryCategoryId is { } catWorkflow
                && await categoryAssignment.ResolveDefaultWorkflowDefinitionIdAsync(catWorkflow, ct).ConfigureAwait(false) is { } defId
                && await workflows.TrySnapshotForSpaceDefinitionAsync(space.Space.Id, defId, ct).ConfigureAwait(false) is { } categorySnap)
            {
                snap = categorySnap;
            }

            var task = WorkTask.Create(
                space.Space.Id, request.ContentId, request.Title ?? string.Empty, request.Notes, assigneeId, request.DueDate,
                current.UserId, now, effectivePriority ?? WorkTaskPriority.Normal, request.StartDate, request.ParentTaskId, request.OriginalEstimateMinutes, request.RemainingEstimateMinutes,
                request.ProgressPercent, request.BlockCompleteWhenOpenChildren ?? true, request.BlockCompleteWhenMandatoryIncomplete ?? true);
            task.BindWorkflow(snap.DefinitionId, snap.Version, snap.OpenStatusId);
            task.AssignNumber(await taskNumbers.AllocateAsync(ct).ConfigureAwait(false), now);
            if (request.PrimaryCategoryId is { } catOnCreate)
            {
                task.SetPrimaryCategory(catOnCreate, now);
            }

            if (TryParseVisibility(request.Visibility, out var visibilityOnCreate))
            {
                task.SetVisibility(visibilityOnCreate, now);
            }

            db.WorkTasks.Add(task);
            await SyncPrimaryContentLinkAsync(task, ct).ConfigureAwait(false);
            var assignRequest = assigneeId == request.AssigneeId
                ? request
                : request with { AssigneeId = assigneeId };
            await ApplyAssigneesAsync(task, space, assignRequest, isCreate: true, now, ct).ConfigureAwait(false);
            await TaskCollaborationService.AutoWatchAsync(db, task.Id, current.UserId, now, ct).ConfigureAwait(false);
            db.Publish(WikiEventTypes.TaskCreated, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
            await SaveTaskChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskDto>.Success((await ToDtosAsync([task], new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false))[0]);
        }
        catch (DomainException ex)
        {
            return Result<TaskDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<TaskDto>.Failure(ETags.PreconditionFailed);
        }
        catch (DbUpdateException)
        {
            return Result<TaskDto>.Failure(AssigneeConflict);
        }
    }

    public async Task<Result<TaskDto>> UpdateAsync(Guid id, int expectedRevision, TaskRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        var canEdit = await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false);
        var canAssignOnly = !canEdit
            && await taskPermissions.CanAssignTaskAsync(task, space, ct).ConfigureAwait(false)
            && IsAssigneeOnlyUpdate(task, request);
        if (!canEdit && !canAssignOnly)
        {
            return Result<TaskDto>.Failure(WikiErrors.Forbidden);
        }

        if (task.Revision != expectedRevision)
        {
            return Result<TaskDto>.Failure(ETags.PreconditionFailed);
        }

        if (canAssignOnly)
        {
            try
            {
                var nowAssign = clock.UtcNow;
                await ApplyAssigneesAsync(task, space, request, isCreate: false, nowAssign, ct).ConfigureAwait(false);
                db.Publish(WikiEventTypes.TaskUpdated, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), nowAssign);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }
            catch (DomainException ex)
            {
                return Result<TaskDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
            }

            return await GetAsync(id, ct).ConfigureAwait(false);
        }

        if (!TryParsePriority(request.Priority, out var priority))
        {
            return Result<TaskDto>.Failure(PriorityInvalid);
        }

        var check = await ValidateAsync(space, request, excludeTaskId: id, ct).ConfigureAwait(false);
        if (check is not null)
        {
            return Result<TaskDto>.Failure(check);
        }

        var now = clock.UtcNow;
        var prevOriginal = task.OriginalEstimateMinutes;
        var prevRemaining = task.RemainingEstimateMinutes;
        var prevProgress = task.ProgressPercent;
        var prevDue = task.DueDate;
        try
        {
            if (request.OriginalEstimateMinutes != task.OriginalEstimateMinutes)
            {
                await TaskAllocationService.EnsureOriginalSupportsAllocationsAsync(db, task.Id, request.OriginalEstimateMinutes, ct).ConfigureAwait(false);
            }

            task.Update(
                request.ContentId, request.Title ?? string.Empty, request.Notes, request.AssigneeId, request.DueDate, now,
                priority,
                request.StartDate, setStartDate: true,
                request.ParentTaskId, setParent: true,
                request.OriginalEstimateMinutes, setOriginalEstimate: true,
                request.RemainingEstimateMinutes, setRemainingEstimate: true,
                request.ProgressPercent, setProgress: true,
                request.BlockCompleteWhenOpenChildren,
                request.BlockCompleteWhenMandatoryIncomplete);
            if (prevDue != task.DueDate)
            {
                foreach (var r in await db.TaskReminders.Where(x => x.TaskId == task.Id).ToListAsync(ct).ConfigureAwait(false))
                {
                    r.ClearDelivery();
                }
            }

            await SyncPrimaryContentLinkAsync(task, ct).ConfigureAwait(false);
            if (request.SetPrimaryCategory)
            {
                task.SetPrimaryCategory(request.PrimaryCategoryId, now);
            }

            if (request.SetVisibility)
            {
                if (!TryParseVisibility(request.Visibility, out var vis))
                {
                    return Result<TaskDto>.Failure(VisibilityInvalid);
                }

                task.SetVisibility(vis, now);
            }

            await ApplyAssigneesAsync(task, space, request, isCreate: false, now, ct).ConfigureAwait(false);
            if (request.ClearSlaResolveBy == true)
            {
                task.SetSlaResolveBy(null, now);
            }
            else if (request.SlaResolveBy is { } sla)
            {
                task.SetSlaResolveBy(sla, now);
            }

            db.Publish(WikiEventTypes.TaskUpdated, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
            if (prevOriginal != task.OriginalEstimateMinutes)
            {
                db.Publish(WikiEventTypes.TaskEstimateOriginalChanged, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, $"{task.Title}: {Fmt(prevOriginal)} → {Fmt(task.OriginalEstimateMinutes)}", null, task.Id), now);
            }

            if (prevRemaining != task.RemainingEstimateMinutes)
            {
                db.Publish(WikiEventTypes.TaskEstimateRemainingChanged, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, $"{task.Title}: {Fmt(prevRemaining)} → {Fmt(task.RemainingEstimateMinutes)}", null, task.Id), now);
            }

            if (prevProgress != task.ProgressPercent)
            {
                db.Publish(WikiEventTypes.TaskProgressChanged, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, $"{task.Title}: {Fmt(prevProgress)} → {Fmt(task.ProgressPercent)}", null, task.Id), now);
            }

            await SaveTaskChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskDto>.Success((await ToDtosAsync([task], new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false))[0]);
        }
        catch (DomainException ex)
        {
            return Result<TaskDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<TaskDto>.Failure(ETags.PreconditionFailed);
        }
        catch (DbUpdateException)
        {
            return Result<TaskDto>.Failure(AssigneeConflict);
        }
    }

    /// <summary>Active assignees, or full soft-removed history when <paramref name="includeRemoved"/> (Edit).</summary>
    public async Task<Result<IReadOnlyList<TaskAssigneeDto>>> ListAssigneesAsync(Guid id, bool includeRemoved, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskAssigneeDto>>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (includeRemoved && !space.CanWrite(PermissionAction.Edit))
        {
            return Result<IReadOnlyList<TaskAssigneeDto>>.Failure(WikiErrors.Forbidden);
        }

        var q = db.TaskAssignees.AsNoTracking().Where(a => a.TaskId == task.Id);
        if (!includeRemoved)
        {
            q = q.Where(a => a.RemovedAt == null);
        }

        var rows = await q.OrderByDescending(a => a.AssignedAt).ToListAsync(ct).ConfigureAwait(false);
        if (rows.Count == 0 && !includeRemoved && task.AssigneeId is { } legacy)
        {
            var names = await directory.GetUserNamesAsync([legacy], ct).ConfigureAwait(false);
            return Result<IReadOnlyList<TaskAssigneeDto>>.Success([
                new TaskAssigneeDto(legacy, names.GetValueOrDefault(legacy), TaskAssigneeRoles.Responsible, true),
            ]);
        }

        var userIds = rows.Select(r => r.UserId).Concat(rows.Select(r => r.AssignedBy)).Distinct().ToList();
        var namesMap = await directory.GetUserNamesAsync(userIds, ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskAssigneeDto>>.Success(rows.Select(r => new TaskAssigneeDto(
            r.UserId, namesMap.GetValueOrDefault(r.UserId), r.Role, r.IsPrimary, r.AssignedAt, r.RemovedAt, r.AssignedBy, namesMap.GetValueOrDefault(r.AssignedBy))).ToList());
    }

    public async Task<Result<TaskDto>> SetDoneAsync(Guid id, bool done, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (done)
        {
            if (!await MayMarkDoneAsync(task, space, ct).ConfigureAwait(false))
            {
                return Result<TaskDto>.Failure(WikiErrors.Forbidden);
            }
        }
        else if (!await MayReopenAsync(task, space, ct).ConfigureAwait(false))
        {
            return Result<TaskDto>.Failure(WikiErrors.Forbidden);
        }

        var key = done ? "complete" : "reopen";
        var tr = await transitions.TransitionByKeyAsync(id, task.Revision, key, ct).ConfigureAwait(false);
        if (!tr.IsSuccess)
        {
            return Result<TaskDto>.Failure(tr.Error!);
        }

        var after = await LoadAsync(id, track: false, ct).ConfigureAwait(false);
        return Result<TaskDto>.Success((await ToDtosAsync([after.Value.Task], new Dictionary<Guid, SpaceRights> { [after.Value.Space.Space.Id] = after.Value.Space }, ct).ConfigureAwait(false))[0]);
    }

    public Task<Result> TransitionAsync(Guid id, int expectedRevision, TaskTransitionRequest body, CancellationToken ct) =>
        transitions.TransitionAsync(id, expectedRevision, body, ct);

    public Task<Result<TaskTransitionsDto>> ListTransitionsAsync(Guid id, CancellationToken ct) =>
        transitions.ListAsync(id, ct);

    /// <summary>Used by checklist service — View, or Edit when <paramref name="requireEdit"/>.</summary>
    public async Task<Result<(WorkTask Task, SpaceRights Space)>> LoadForCollaborationAsync(Guid id, CancellationToken ct, bool requireEdit = false)
    {
        var loaded = await LoadAsync(id, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded;
        }

        if (requireEdit && !await taskPermissions.CanEditTaskAsync(loaded.Value.Task, loaded.Value.Space, ct).ConfigureAwait(false))
        {
            return Result<(WorkTask, SpaceRights)>.Failure(WikiErrors.Forbidden);
        }

        return loaded;
    }

    public async Task<Result<IReadOnlyList<TaskDto>>> ListChildrenAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskDto>>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        var rows = await Order(db.WorkTasks.AsNoTracking().Where(t => t.ParentTaskId == task.Id && t.ArchivedAt == null))
            .Take(MaxListed).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskDto>>.Success(await ToDtosAsync(rows, new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskDto>> PromoteAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (!space.CanWrite(PermissionAction.Edit))
        {
            return Result<TaskDto>.Failure(WikiErrors.Forbidden);
        }

        var now = clock.UtcNow;
        task.ClearParent(now);
        db.Publish(WikiEventTypes.TaskUpdated, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskDto>.Success((await ToDtosAsync([task], new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false))[0]);
    }

    public async Task<Result<TaskDto>> ArchiveAsync(Guid id, bool restore, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (!await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false))
        {
            return Result<TaskDto>.Failure(WikiErrors.Forbidden);
        }

        var now = clock.UtcNow;
        if (restore)
        {
            task.Restore(now);
        }
        else
        {
            task.Archive(now);
            var recurrence = await db.TaskRecurrences.FirstOrDefaultAsync(r => r.TaskId == task.Id, ct).ConfigureAwait(false);
            recurrence?.Deactivate(now);
            db.Publish(WikiEventTypes.TaskArchived, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskDto>.Success((await ToDtosAsync([task], new Dictionary<Guid, SpaceRights> { [space.Space.Id] = space }, ct).ConfigureAwait(false))[0]);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (!await taskPermissions.CanDeleteTaskAsync(task, space, ct).ConfigureAwait(false))
        {
            return Result.Failure(WikiErrors.Forbidden);
        }

        if (await db.WorkTasks.AsNoTracking().AnyAsync(c => c.ParentTaskId == task.Id, ct).ConfigureAwait(false))
        {
            return Result.Failure(HasChildren);
        }

        db.Publish(WikiEventTypes.TaskUpdated, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, task.Title, null, task.Id), clock.UtcNow);
        db.WorkTasks.Remove(task);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<TaskExport>> ExportCsvAsync(string spaceKey, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null || !space.CanView)
        {
            return Result<TaskExport>.Failure(NotFound);
        }

        if (!await taskPermissions.CanExportForSpaceAsync(space, ct).ConfigureAwait(false))
        {
            return Result<TaskExport>.Failure(WikiErrors.Forbidden);
        }

        var list = await ListAsync(spaceKey, null, null, ct).ConfigureAwait(false);
        if (!list.IsSuccess)
        {
            return Result<TaskExport>.Failure(list.Error!);
        }

        var sb = new StringBuilder("﻿");
        sb.Append("Number,Title,Category,Visibility,Status,Workflow status,Priority,Assignee,Due date,Start date,Estimate (min),Completed at,Archived,SLA breached,Notes\r\n");
        foreach (var t in list.Value!.Items)
        {
            var category = t.CategoryPath.Count > 0 ? string.Join(" / ", t.CategoryPath) : string.Empty;
            sb.Append(string.Join(',', new[]
            {
                t.DisplayNumber, t.Title, category, t.Visibility, t.Status, t.WorkflowStatus?.Name ?? string.Empty, t.Priority, t.AssigneeName ?? string.Empty, t.DueDate ?? string.Empty,
                t.StartDate ?? string.Empty,
                t.OriginalEstimateMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                t.CompletedAt?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
                t.ArchivedAt is null ? string.Empty : "Yes",
                t.SlaBreachedAt is null ? string.Empty : "Yes",
                t.Notes ?? string.Empty,
            }.Select(Csv))).Append("\r\n");
        }

        return Result<TaskExport>.Success(new TaskExport($"tasks-{Raavi.Wiki.Domain.Space.NormalizeKey(spaceKey)}.csv", Encoding.UTF8.GetBytes(sb.ToString())));
    }

    public static string Csv(string value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            v = "'" + v;
        }

        return v.Contains('"', StringComparison.Ordinal) || v.Contains(',', StringComparison.Ordinal) || v.Contains('\n', StringComparison.Ordinal) || v.Contains('\r', StringComparison.Ordinal)
            ? "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : v;
    }

    private async Task SaveTaskChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw; // revision / ETag path maps separately when caught higher if needed
        }
    }

    private async Task ApplyAssigneesAsync(WorkTask task, SpaceRights space, TaskRequest request, bool isCreate, DateTimeOffset now, CancellationToken ct)
    {
        var existing = await db.TaskAssignees.Where(a => a.TaskId == task.Id && a.RemovedAt == null).ToListAsync(ct).ConfigureAwait(false);
        var unassigned = new List<Guid>();

        // Explicit assignees list wins; otherwise keep dual-write from AssigneeId.
        if (request.Assignees is not null)
        {
            var desired = NormalizeDesiredAssignees(request.Assignees);
            foreach (var d in desired)
            {
                var err = await EnsureCanAssignAsync(space, d.UserId, ct).ConfigureAwait(false);
                if (err is not null)
                {
                    throw new DomainException(err.Code, err.Message);
                }
            }

            foreach (var row in existing.Where(e => e.RemovedAt is null).ToList())
            {
                if (!desired.Any(d => d.UserId == row.UserId))
                {
                    unassigned.Add(row.UserId);
                    SoftUnassign(row, space, task, now);
                }
            }

            foreach (var d in desired)
            {
                var hit = existing.FirstOrDefault(e => e.UserId == d.UserId && e.RemovedAt is null);
                if (hit is null)
                {
                    AddAssignee(task, space, d.UserId, d.Role, d.Primary, now);
                }
                else if (!string.Equals(hit.Role, d.Role, StringComparison.Ordinal))
                {
                    // Role change: soft-remove + insert so history keeps the previous role.
                    SoftUnassign(hit, space, task, now);
                    AddAssignee(task, space, d.UserId, d.Role, d.Primary, now);
                }
                else if (hit.IsPrimary != d.Primary)
                {
                    hit.SetPrimary(d.Primary);
                }
            }

            var primaryId = desired.FirstOrDefault(d => d.Role == TaskAssigneeRoles.Responsible).UserId;
            task.SetPrimaryAssignee(primaryId == Guid.Empty ? null : primaryId, now);
            if (unassigned.Count > 0)
            {
                await TaskAllocationService.RemoveAllocationsForUsersAsync(db, task.Id, unassigned, ct).ConfigureAwait(false);
            }

            return;
        }

        // Legacy single AssigneeId path (does not clear Contributors / other roles).
        if (request.AssigneeId is { } assignee)
        {
            var err = await EnsureCanAssignAsync(space, assignee, ct).ConfigureAwait(false);
            if (err is not null)
            {
                throw new DomainException(err.Code, err.Message);
            }
        }

        foreach (var row in existing.Where(e => e.Role == TaskAssigneeRoles.Responsible && e.RemovedAt is null).ToList())
        {
            if (request.AssigneeId is null || row.UserId != request.AssigneeId)
            {
                unassigned.Add(row.UserId);
                SoftUnassign(row, space, task, now, publish: !isCreate);
            }
        }

        if (request.AssigneeId is { } aid)
        {
            var active = existing.FirstOrDefault(e => e.UserId == aid && e.RemovedAt is null);
            if (active is null)
            {
                AddAssignee(task, space, aid, TaskAssigneeRoles.Responsible, primary: true, now);
            }
            else if (!string.Equals(active.Role, TaskAssigneeRoles.Responsible, StringComparison.Ordinal))
            {
                SoftUnassign(active, space, task, now, publish: !isCreate);
                AddAssignee(task, space, aid, TaskAssigneeRoles.Responsible, primary: true, now);
            }
            else
            {
                active.SetPrimary(true);
            }
        }

        task.SetPrimaryAssignee(request.AssigneeId, now);
        if (unassigned.Count > 0)
        {
            await TaskAllocationService.RemoveAllocationsForUsersAsync(db, task.Id, unassigned, ct).ConfigureAwait(false);
        }
    }

    private static List<(Guid UserId, string Role, bool Primary)> NormalizeDesiredAssignees(IReadOnlyList<TaskAssigneeWrite> rows)
    {
        var byUser = new Dictionary<Guid, string>();
        foreach (var row in rows)
        {
            if (row.UserId is not { } uid)
            {
                continue;
            }

            byUser[uid] = TaskAssigneeRoles.Normalize(row.Role ?? TaskAssigneeRoles.Responsible);
        }

        var desired = byUser.Select(kv => (UserId: kv.Key, Role: kv.Value, Primary: false)).ToList();
        if (desired.Count(d => d.Role == TaskAssigneeRoles.Responsible) > 1)
        {
            throw new DomainException(MultipleResponsible.Code, MultipleResponsible.Message);
        }

        for (var i = 0; i < desired.Count; i++)
        {
            var d = desired[i];
            desired[i] = (d.UserId, d.Role, d.Role == TaskAssigneeRoles.Responsible);
        }

        return desired;
    }

    private void SoftUnassign(TaskAssignee row, SpaceRights space, WorkTask task, DateTimeOffset now, bool publish = true)
    {
        row.Remove(now);
        if (publish)
        {
            db.Publish(WikiEventTypes.TaskUnassigned, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, $"{task.Title} · {row.Role}", null, task.Id), now);
        }
    }

    private void AddAssignee(WorkTask task, SpaceRights space, Guid userId, string role, bool primary, DateTimeOffset now)
    {
        db.TaskAssignees.Add(TaskAssignee.Assign(task.Id, userId, role, primary, current.UserId, now));
        db.Publish(WikiEventTypes.TaskAssigned, new WikiEvent(space.Space.Id, task.ContentId, current.UserId, $"{task.Title} · {role}", null, task.Id), now);
    }

    private async Task<Error?> EnsureCanAssignAsync(SpaceRights space, Guid userId, CancellationToken ct)
    {
        var principal = await directory.GetPrincipalAsync(userId, fresh: false, ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return AssigneeInvalid;
        }

        if (!(await authz.GetSpaceRightsAsync(space.Space, principal, ct).ConfigureAwait(false)).CanView)
        {
            return AssigneeNoAccess;
        }

        return null;
    }

    private static IQueryable<WorkTask> Filter(IQueryable<WorkTask> q, string? status) =>
        Enum.TryParse<WorkTaskStatus>(status, true, out var s) ? q.Where(t => t.Status == s) : q;

    private static IOrderedQueryable<WorkTask> Order(IQueryable<WorkTask> q) =>
        q.OrderBy(t => t.Status).ThenByDescending(t => t.Priority).ThenBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id);

    private static IQueryable<WorkTask> AfterCursor(IQueryable<WorkTask> q, WorkTask anchor) =>
        q.Where(t =>
            (int)t.Status > (int)anchor.Status
            || ((int)t.Status == (int)anchor.Status && (int)t.Priority < (int)anchor.Priority)
            || ((int)t.Status == (int)anchor.Status && t.Priority == anchor.Priority && t.DueDate == null && anchor.DueDate != null)
            || ((int)t.Status == (int)anchor.Status && t.Priority == anchor.Priority
                && (t.DueDate == null) == (anchor.DueDate == null) && t.DueDate != null && anchor.DueDate != null && t.DueDate > anchor.DueDate)
            || ((int)t.Status == (int)anchor.Status && t.Priority == anchor.Priority
                && (t.DueDate == null) == (anchor.DueDate == null)
                && (t.DueDate == null || t.DueDate == anchor.DueDate) && t.CreatedAt > anchor.CreatedAt)
            || ((int)t.Status == (int)anchor.Status && t.Priority == anchor.Priority
                && (t.DueDate == null) == (anchor.DueDate == null)
                && (t.DueDate == null || t.DueDate == anchor.DueDate) && t.CreatedAt == anchor.CreatedAt && t.Id > anchor.Id));

    private static string Fmt(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "—";

    private static string Fmt(byte? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "—";

    private async Task<bool> MayMarkDoneAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        if (space.Space.Status != SpaceStatus.Active || !space.CanView)
        {
            return false;
        }

        if (!await TaskCompletionRules.HasResponsibleAssigneeAsync(db, task, ct).ConfigureAwait(false))
        {
            return await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false);
        }

        return await TaskCompletionRules.IsResponsibleAssigneeAsync(db, task, current.UserId, ct).ConfigureAwait(false);
    }

    private async Task<bool> MayReopenAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        if (space.Space.Status != SpaceStatus.Active || !space.CanView)
        {
            return false;
        }

        if (await taskPermissions.CanEditTaskAsync(task, space, ct).ConfigureAwait(false))
        {
            return true;
        }

        return await TaskCompletionRules.IsResponsibleAssigneeAsync(db, task, current.UserId, ct).ConfigureAwait(false);
    }

    private async Task<Result<(WorkTask Task, SpaceRights Space)>> LoadAsync(Guid id, bool track, CancellationToken ct)
    {
        var task = await (track ? db.WorkTasks : db.WorkTasks.AsNoTracking()).FirstOrDefaultAsync(t => t.Id == id, ct).ConfigureAwait(false);
        var space = task is null ? null : await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == task.SpaceId, ct).ConfigureAwait(false);
        if (task is null || space is null)
        {
            return Result<(WorkTask, SpaceRights)>.Failure(NotFound);
        }

        var rights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<(WorkTask, SpaceRights)>.Failure(NotFound);
        }

        return await taskVisibility.CanViewAsync(task, ct).ConfigureAwait(false)
            ? Result<(WorkTask, SpaceRights)>.Success((task, rights))
            : Result<(WorkTask, SpaceRights)>.Failure(NotFound);
    }

    private async Task<Error?> ValidateAsync(SpaceRights space, TaskRequest request, Guid? excludeTaskId, CancellationToken ct)
    {
        if (request.AssigneeId is { } assignee)
        {
            var err = await EnsureCanAssignAsync(space, assignee, ct).ConfigureAwait(false);
            if (err is not null)
            {
                return err;
            }
        }

        if (request.Assignees is { } list)
        {
            try
            {
                _ = NormalizeDesiredAssignees(list);
            }
            catch (DomainException ex)
            {
                return new Error(ex.Code, ex.Message, ErrorKind.Validation);
            }

            foreach (var row in list.Where(r => r.UserId is not null))
            {
                var err = await EnsureCanAssignAsync(space, row.UserId!.Value, ct).ConfigureAwait(false);
                if (err is not null)
                {
                    return err;
                }
            }
        }

        if (request.ProgressPercent is > 100)
        {
            return ProgressInvalid;
        }

        if (request.PrimaryCategoryId is { } categoryId
            && await categoryAssignment.ValidateCategoryForTaskAsync(categoryId, ct).ConfigureAwait(false) is { } categoryError)
        {
            return categoryError;
        }

        if (request.ContentId is { } content && !await db.Nodes.AnyAsync(n => n.Id == content && n.SpaceId == space.Space.Id && n.Status != ContentStatus.Trashed, ct).ConfigureAwait(false))
        {
            return ContentInvalid;
        }

        if (request.ParentTaskId is { } parent)
        {
            if (excludeTaskId is { } self && parent == self)
            {
                return ParentInvalid;
            }

            var p = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == parent && t.SpaceId == space.Space.Id && t.ArchivedAt == null, ct).ConfigureAwait(false);
            if (p is null)
            {
                return ParentInvalid;
            }

            // Depth of parent + 1 for the new child; cycle: parent chain must not include self.
            var depth = 1;
            var walk = p.ParentTaskId;
            var guard = 0;
            while (walk is { } w && guard++ < WorkTask.MaxParentDepth + 2)
            {
                if (excludeTaskId is { } id && w == id)
                {
                    return ParentInvalid;
                }

                depth++;
                if (depth >= WorkTask.MaxParentDepth)
                {
                    return ParentTooDeep;
                }

                walk = await db.WorkTasks.AsNoTracking().Where(t => t.Id == w).Select(t => t.ParentTaskId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <summary>Assignee list/id changes only — for scoped <see cref="TaskPermissions.Assign"/> without edit.</summary>
    private static bool IsAssigneeOnlyUpdate(WorkTask task, TaskRequest request)
    {
        if (request.Assignees is null && request.AssigneeId is null)
        {
            return false;
        }

        if (request.SetPrimaryCategory || request.SetVisibility || request.ClearSlaResolveBy == true || request.SlaResolveBy is not null)
        {
            return false;
        }

        if (request.ContentId is not null && request.ContentId != task.ContentId)
        {
            return false;
        }

        if (request.Title is not null && !string.Equals(request.Title.Trim(), task.Title, StringComparison.Ordinal))
        {
            return false;
        }

        if (request.Notes is not null && request.Notes != task.Notes)
        {
            return false;
        }

        if (request.DueDate is not null && request.DueDate != task.DueDate)
        {
            return false;
        }

        if (request.StartDate is not null && request.StartDate != task.StartDate)
        {
            return false;
        }

        if (request.ParentTaskId is not null && request.ParentTaskId != task.ParentTaskId)
        {
            return false;
        }

        if (request.OriginalEstimateMinutes is not null && request.OriginalEstimateMinutes != task.OriginalEstimateMinutes)
        {
            return false;
        }

        if (request.RemainingEstimateMinutes is not null && request.RemainingEstimateMinutes != task.RemainingEstimateMinutes)
        {
            return false;
        }

        if (request.ProgressPercent is not null && request.ProgressPercent != task.ProgressPercent)
        {
            return false;
        }

        if (request.Priority is not null && !string.Equals(request.Priority, task.Priority.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool TryParsePriority(string? raw, out WorkTaskPriority? priority)
    {
        priority = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (!Enum.TryParse<WorkTaskPriority>(raw, ignoreCase: true, out var parsed))
        {
            return false;
        }

        priority = parsed;
        return true;
    }

    private static bool TryParseVisibility(string? raw, out WorkTaskVisibility visibility)
    {
        visibility = WorkTaskVisibility.Organizational;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        return Enum.TryParse<WorkTaskVisibility>(raw, ignoreCase: true, out visibility);
    }

    private async Task<List<WorkTask>> BackfillAndRefreshAsync(List<WorkTask> rows, CancellationToken ct)
    {
        if (rows.Count == 0 || rows.All(t => t.StatusId is not null))
        {
            return rows;
        }

        var missing = rows.Where(t => t.StatusId is null).Select(t => t.Id).ToList();
        var tracked = await db.WorkTasks.Where(t => missing.Contains(t.Id)).ToListAsync(ct).ConfigureAwait(false);
        foreach (var task in tracked)
        {
            await workflows.EnsureTaskWorkflowAsync(task, ct).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var order = rows.Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i);
        return await db.WorkTasks.AsNoTracking().Where(t => rows.Select(r => r.Id).Contains(t.Id))
            .ToListAsync(ct).ConfigureAwait(false) is { } fresh
            ? fresh.OrderBy(t => order[t.Id]).ToList()
            : rows;
    }

    private async Task<IReadOnlyList<TaskDto>> ToDtosAsync(IReadOnlyList<WorkTask> tasks, Dictionary<Guid, SpaceRights> rights, CancellationToken ct)
    {
        var list = tasks as List<WorkTask> ?? tasks.ToList();
        var ids = list.ConvertAll(t => t.Id);
        var assigneeRows = await db.TaskAssignees.AsNoTracking()
            .Where(a => ids.Contains(a.TaskId) && a.RemovedAt == null)
            .ToListAsync(ct).ConfigureAwait(false);
        var userIds = list.Select(t => t.AssigneeId)
            .Concat(list.Select(t => (Guid?)t.CreatedBy))
            .Concat(assigneeRows.Select(a => (Guid?)a.UserId))
            .OfType<Guid>().Distinct().ToList();
        var names = await directory.GetUserNamesAsync(userIds, ct).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var me = current.UserId;
        var byTask = assigneeRows.GroupBy(a => a.TaskId).ToDictionary(g => g.Key, g => g.ToList());
        var childCounts = await db.WorkTasks.AsNoTracking()
            .Where(c => c.ParentTaskId != null && ids.Contains(c.ParentTaskId.Value) && c.ArchivedAt == null)
            .GroupBy(c => c.ParentTaskId!.Value)
            .Select(g => new { ParentId = g.Key, Total = g.Count(), Open = g.Count(x => x.Status == WorkTaskStatus.Open) })
            .ToListAsync(ct).ConfigureAwait(false);
        var childMap = childCounts.ToDictionary(x => x.ParentId, x => (x.Total, x.Open));

        var checklistIds = await db.TaskChecklists.AsNoTracking().Where(c => ids.Contains(c.TaskId))
            .Select(c => new { c.Id, c.TaskId }).ToListAsync(ct).ConfigureAwait(false);
        var checklistIdList = checklistIds.ConvertAll(c => c.Id);
        var checklistItems = checklistIdList.Count == 0
            ? []
            : await db.TaskChecklistItems.AsNoTracking().Where(i => checklistIdList.Contains(i.ChecklistId))
                .Select(i => new { i.ChecklistId, i.IsDone }).ToListAsync(ct).ConfigureAwait(false);
        var statusIds = list.Select(t => t.StatusId).OfType<Guid>().Distinct().ToList();
        var statusMap = await workflows.LoadStatusDtosAsync(statusIds, ct).ConfigureAwait(false);

        var progressByTask = checklistIds.GroupBy(c => c.TaskId).ToDictionary(
            g => g.Key,
            g =>
            {
                var itemRows = checklistItems.Where(i => g.Any(c => c.Id == i.ChecklistId)).ToList();
                if (itemRows.Count == 0)
                {
                    return (int?)null;
                }

                return (int)Math.Round(100.0 * itemRows.Count(i => i.IsDone) / itemRows.Count);
            });

        var attachmentCounts = await db.TaskAttachments.AsNoTracking()
            .Where(a => ids.Contains(a.TaskId) && a.DeletedAt == null)
            .GroupBy(a => a.TaskId)
            .Select(g => new { TaskId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TaskId, x => x.Count, ct).ConfigureAwait(false);

        var taskGrants = await taskPermissions.GetGrantsAsync(ct).ConfigureAwait(false);
        var categoryParent = await db.TaskCategories.AsNoTracking()
            .Select(c => new { c.Id, c.ParentCategoryId })
            .ToDictionaryAsync(c => c.Id, c => c.ParentCategoryId, ct).ConfigureAwait(false);
        var categoryPaths = await categoryAssignment.BuildCategoryPathsAsync(
            list.Select(t => t.PrimaryCategoryId).OfType<Guid>().Distinct().ToList(), ct).ConfigureAwait(false);

        var result = new List<TaskDto>(list.Count);
        foreach (var t in list)
        {
            var r = rights[t.SpaceId];
            var rows = byTask.GetValueOrDefault(t.Id) ?? [];
            var assigneeDtos = rows.Select(x => new TaskAssigneeDto(x.UserId, names.GetValueOrDefault(x.UserId), x.Role, x.IsPrimary, x.AssignedAt, null, x.AssignedBy, names.GetValueOrDefault(x.AssignedBy))).ToList();
            if (assigneeDtos.Count == 0 && t.AssigneeId is { } legacy)
            {
                assigneeDtos.Add(new TaskAssigneeDto(legacy, names.GetValueOrDefault(legacy), TaskAssigneeRoles.Responsible, true));
            }

            var canEdit = TaskPermissionService.CanEditTask(taskGrants, t, r, categoryParent);
            var hasResponsible = t.AssigneeId is not null
                || rows.Any(a => a.Role == TaskAssigneeRoles.Responsible)
                || assigneeDtos.Any(a => a.Role == TaskAssigneeRoles.Responsible);
            var isResponsible = t.AssigneeId == me
                || rows.Any(a => a.UserId == me && a.Role == TaskAssigneeRoles.Responsible)
                || assigneeDtos.Any(a => a.UserId == me && a.Role == TaskAssigneeRoles.Responsible);
            var active = r.Space.Status == SpaceStatus.Active && r.CanView;
            var canComplete = active && (!hasResponsible ? canEdit : isResponsible);
            var canReopen = active && (canEdit || isResponsible);
            var children = childMap.GetValueOrDefault(t.Id);

            var catPath = t.PrimaryCategoryId is { } pcid && categoryPaths.TryGetValue(pcid, out var path)
                ? path
                : Array.Empty<string>();
            result.Add(new TaskDto(
                t.Id, t.Number, TaskDisplayNumber.Format(t.Number), t.Visibility.ToString(), t.PrimaryCategoryId, catPath, r.Space.Key, r.Space.Name, t.ContentId, t.Title, t.Notes, t.Status.ToString(), t.Priority.ToString(),
                t.AssigneeId, t.AssigneeId is { } a ? names.GetValueOrDefault(a) : null,
                assigneeDtos,
                t.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.ParentTaskId, t.OriginalEstimateMinutes, t.RemainingEstimateMinutes,
                t.ActualSpentMinutes, t.ProgressPercent, t.BlockCompleteWhenOpenChildren, t.BlockCompleteWhenMandatoryIncomplete,
                children.Total, children.Open, progressByTask.GetValueOrDefault(t.Id), attachmentCounts.GetValueOrDefault(t.Id),
                t.Status == WorkTaskStatus.Open && t.DueDate is { } d && d < today,
                t.SlaResolveBy, t.SlaBreachedAt, t.CompletedAt, t.ArchivedAt, t.CreatedAt, names.GetValueOrDefault(t.CreatedBy), t.Revision,
                t.StatusId is { } sid ? statusMap.GetValueOrDefault(sid) : null,
                new TaskRightsDto(
                    canEdit,
                    canComplete,
                    canReopen,
                    TaskPermissionService.CanDeleteTask(taskGrants, t, r, categoryParent))));
        }

        return result;
    }

    private async Task SyncPrimaryContentLinkAsync(WorkTask task, CancellationToken ct)
    {
        if (task.ContentId is not { } contentId)
        {
            foreach (var link in await db.TaskContentLinks.Where(l => l.TaskId == task.Id && l.IsPrimary).ToListAsync(ct).ConfigureAwait(false))
            {
                link.SetPrimary(false);
            }

            return;
        }

        var now = clock.UtcNow;
        var links = await db.TaskContentLinks.Where(l => l.TaskId == task.Id).ToListAsync(ct).ConfigureAwait(false);
        var match = links.FirstOrDefault(l => l.ContentId == contentId);
        if (match is null)
        {
            if (links.Count < TaskContentLink.MaxPerTask)
            {
                db.TaskContentLinks.Add(TaskContentLink.Create(task.Id, contentId, KnowledgeRelationshipTypes.RelatedTo, isPrimary: true, current.UserId, now));
            }
        }
        else
        {
            match.SetPrimary(true);
        }

        foreach (var other in links.Where(l => l.ContentId != contentId && l.IsPrimary))
        {
            other.SetPrimary(false);
        }
    }
}
