using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskCategoryDto(
    Guid Id,
    Guid? ParentCategoryId,
    string Name,
    string? Code,
    string? Description,
    int SortOrder,
    bool IsActive,
    bool IsArchived,
    bool AllowTaskCreation,
    Guid? DefaultAssigneeUserId,
    Guid? DefaultWorkflowDefinitionId,
    string? DefaultPriority,
    int Revision,
    DateTimeOffset UpdatedAt);

public sealed record TaskCategoryTreeNodeDto(
    Guid Id,
    Guid? ParentCategoryId,
    string Name,
    string? Code,
    bool IsActive,
    bool AllowTaskCreation,
    int SortOrder,
    int DirectTaskCount,
    bool SubtreeHasTasks,
    IReadOnlyList<TaskCategoryTreeNodeDto> Children);

public sealed record TaskCategoryCreateRequest(string Name, string? Code, string? Description, Guid? ParentCategoryId, int? SortOrder);

public sealed record TaskCategoryUpdateRequest(
    string Name,
    string? Code,
    string? Description,
    bool? IsActive,
    bool? AllowTaskCreation,
    Guid? DefaultAssigneeUserId,
    bool SetDefaultAssignee,
    Guid? DefaultWorkflowDefinitionId,
    bool SetDefaultWorkflow,
    string? DefaultPriority,
    bool SetDefaultPriority,
    int? SortOrder);

public sealed record TaskCategoryMoveRequest(Guid? ParentCategoryId, int? InsertIndex);

public sealed class TaskCategoryService(WikiDbContext db, WikiAuthorizer authz, TaskPermissionService taskPermissions, ICurrentUser current, IClock clock)
{
    public static readonly Error NotFound = new("task_category.not_found", "Task category was not found.", ErrorKind.NotFound);
    private static readonly Error Forbidden = new("task_category.forbidden", "You do not have permission to manage task categories.", ErrorKind.Forbidden);
    private static readonly Error DuplicateName = new("task_category.duplicate_name", "A sibling category with this name already exists.", ErrorKind.Conflict);
    private static readonly Error Cycle = new("task_category.cycle", "This move would create a cycle in the category tree.", ErrorKind.Validation);
    private static readonly Error Depth = new("task_category.max_depth", "The category tree cannot exceed the maximum depth.", ErrorKind.Validation);
    private static readonly Error InUse = new("task_category.in_use", "This category cannot be removed while tasks are assigned to it or its subcategories.", ErrorKind.Conflict);

    public async Task<Result<IReadOnlyList<TaskCategoryTreeNodeDto>>> GetTreeAsync(bool includeInactive, CancellationToken ct)
    {
        if (!await IsTenantMemberAsync(ct).ConfigureAwait(false))
        {
            return Result<IReadOnlyList<TaskCategoryTreeNodeDto>>.Failure(Forbidden);
        }

        var query = db.TaskCategories.AsNoTracking().Where(c => !c.IsArchived);
        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        var flat = await query.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct).ConfigureAwait(false);
        var taskCounts = await db.WorkTasks.AsNoTracking()
            .Where(t => t.PrimaryCategoryId != null)
            .GroupBy(t => t.PrimaryCategoryId!.Value)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskCategoryTreeNodeDto>>.Success(BuildTree(flat, taskCounts));
    }

    public async Task<Result<TaskCategoryDto>> GetAsync(Guid id, CancellationToken ct)
    {
        if (!await IsTenantMemberAsync(ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(Forbidden);
        }

        var row = await db.TaskCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        return row is null
            ? Result<TaskCategoryDto>.Failure(NotFound)
            : Result<TaskCategoryDto>.Success(ToDto(row));
    }

    public async Task<Result<TaskCategoryDto>> CreateAsync(TaskCategoryCreateRequest body, CancellationToken ct)
    {
        if (body.ParentCategoryId is { } parentId)
        {
            if (!await taskPermissions.CanManageCategoryAsync(parentId, ct).ConfigureAwait(false))
            {
                return Result<TaskCategoryDto>.Failure(Forbidden);
            }
        }
        else if (!await taskPermissions.CanManageCategoriesAtTenantAsync(ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(Forbidden);
        }

        var now = clock.UtcNow;
        var userId = current.UserId;
        TaskCategory entity;
        if (body.ParentCategoryId is { } parentIdForCreate)
        {
            var parent = await db.TaskCategories.FirstOrDefaultAsync(c => c.Id == parentIdForCreate, ct).ConfigureAwait(false);
            if (parent is null)
            {
                return Result<TaskCategoryDto>.Failure(NotFound);
            }

            var depth = await DepthOfAsync(parent, ct).ConfigureAwait(false);
            if (depth >= TaskCategory.MaxDepth)
            {
                return Result<TaskCategoryDto>.Failure(Depth);
            }

            if (!await SiblingNameAvailableAsync(parentIdForCreate, body.Name, excludeId: null, ct).ConfigureAwait(false))
            {
                return Result<TaskCategoryDto>.Failure(DuplicateName);
            }

            entity = TaskCategory.CreateChild(parentIdForCreate, body.Name, body.Code, body.Description, userId, now, body.SortOrder ?? 0);
        }
        else
        {
            if (!await SiblingNameAvailableAsync(null, body.Name, excludeId: null, ct).ConfigureAwait(false))
            {
                return Result<TaskCategoryDto>.Failure(DuplicateName);
            }

            entity = TaskCategory.CreateRoot(body.Name, body.Code, body.Description, userId, now, body.SortOrder ?? 0);
        }

        db.TaskCategories.Add(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskCategoryDto>.Success(ToDto(entity));
    }

    public async Task<Result<TaskCategoryDto>> UpdateAsync(Guid id, int expectedRevision, TaskCategoryUpdateRequest body, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageCategoryAsync(id, ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(Forbidden);
        }

        var entity = await db.TaskCategories.FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result<TaskCategoryDto>.Failure(NotFound);
        }

        if (entity.Revision != expectedRevision)
        {
            return Result<TaskCategoryDto>.Failure(ETags.PreconditionFailed);
        }

        if (!await SiblingNameAvailableAsync(entity.ParentCategoryId, body.Name, excludeId: id, ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(DuplicateName);
        }

        WorkTaskPriority? priority = null;
        if (body.SetDefaultPriority && !string.IsNullOrWhiteSpace(body.DefaultPriority)
            && Enum.TryParse<WorkTaskPriority>(body.DefaultPriority, true, out var parsed))
        {
            priority = parsed;
        }

        entity.Update(
            body.Name,
            body.Code,
            body.Description,
            body.IsActive,
            body.AllowTaskCreation,
            body.DefaultAssigneeUserId,
            body.SetDefaultAssignee,
            body.DefaultWorkflowDefinitionId,
            body.SetDefaultWorkflow,
            body.SetDefaultPriority ? priority : null,
            body.SetDefaultPriority,
            body.SortOrder,
            current.UserId,
            clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskCategoryDto>.Success(ToDto(entity));
    }

    public async Task<Result<TaskCategoryDto>> MoveAsync(Guid id, int expectedRevision, TaskCategoryMoveRequest body, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageCategoryAsync(id, ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(Forbidden);
        }

        var entity = await db.TaskCategories.FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result<TaskCategoryDto>.Failure(NotFound);
        }

        if (entity.Revision != expectedRevision)
        {
            return Result<TaskCategoryDto>.Failure(ETags.PreconditionFailed);
        }

        if (body.ParentCategoryId is { } newParentId)
        {
            if (newParentId == id)
            {
                return Result<TaskCategoryDto>.Failure(Cycle);
            }

            var parent = await db.TaskCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == newParentId, ct).ConfigureAwait(false);
            if (parent is null)
            {
                return Result<TaskCategoryDto>.Failure(NotFound);
            }

            if (await IsDescendantAsync(newParentId, id, ct).ConfigureAwait(false))
            {
                return Result<TaskCategoryDto>.Failure(Cycle);
            }

            var newDepth = await DepthOfAsync(parent, ct).ConfigureAwait(false) + 1;
            var subtreeHeight = await SubtreeHeightAsync(id, ct).ConfigureAwait(false);
            if (newDepth + subtreeHeight > TaskCategory.MaxDepth)
            {
                return Result<TaskCategoryDto>.Failure(Depth);
            }

            if (!await SiblingNameAvailableAsync(newParentId, entity.Name, excludeId: id, ct).ConfigureAwait(false))
            {
                return Result<TaskCategoryDto>.Failure(DuplicateName);
            }
        }
        else if (!await SiblingNameAvailableAsync(null, entity.Name, excludeId: id, ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(DuplicateName);
        }

        entity.MoveTo(body.ParentCategoryId, current.UserId, clock.UtcNow);
        var insertIndex = body.InsertIndex ?? await SiblingCountAsync(body.ParentCategoryId, excludeId: id, ct).ConfigureAwait(false);
        await ReorderAmongSiblingsAsync(entity, insertIndex, ct).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskCategoryDto>.Success(ToDto(entity));
    }

    public async Task<Result<TaskCategoryDto>> ArchiveAsync(Guid id, int expectedRevision, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageCategoryAsync(id, ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(Forbidden);
        }

        var entity = await db.TaskCategories.FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result<TaskCategoryDto>.Failure(NotFound);
        }

        if (entity.Revision != expectedRevision)
        {
            return Result<TaskCategoryDto>.Failure(ETags.PreconditionFailed);
        }

        if (await SubtreeHasTasksAsync(id, ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryDto>.Failure(InUse);
        }

        entity.Archive(current.UserId, clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskCategoryDto>.Success(ToDto(entity));
    }

    private async Task<bool> SubtreeHasTasksAsync(Guid categoryId, CancellationToken ct)
    {
        var subtreeIds = await CollectSubtreeIdsAsync(categoryId, ct).ConfigureAwait(false);
        return await db.WorkTasks.AsNoTracking()
            .AnyAsync(t => t.PrimaryCategoryId != null && subtreeIds.Contains(t.PrimaryCategoryId.Value), ct)
            .ConfigureAwait(false);
    }

    private async Task<HashSet<Guid>> CollectSubtreeIdsAsync(Guid categoryId, CancellationToken ct)
    {
        var flat = await db.TaskCategories.AsNoTracking()
            .Where(c => !c.IsArchived)
            .Select(c => new { c.Id, c.ParentCategoryId })
            .ToListAsync(ct).ConfigureAwait(false);
        var byParent = flat.ToLookup(c => c.ParentCategoryId);
        var ids = new HashSet<Guid> { categoryId };
        void Walk(Guid id)
        {
            foreach (var child in byParent[id])
            {
                if (ids.Add(child.Id))
                {
                    Walk(child.Id);
                }
            }
        }

        Walk(categoryId);
        return ids;
    }

    private async Task<int> SiblingCountAsync(Guid? parentId, Guid? excludeId, CancellationToken ct) =>
        await db.TaskCategories
            .CountAsync(c => c.ParentCategoryId == parentId && !c.IsArchived && c.Id != excludeId, ct)
            .ConfigureAwait(false);

    private async Task ReorderAmongSiblingsAsync(TaskCategory entity, int insertIndex, CancellationToken ct)
    {
        var parentId = entity.ParentCategoryId;
        var siblings = await db.TaskCategories
            .Where(c => c.ParentCategoryId == parentId && !c.IsArchived && c.Id != entity.Id)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(ct).ConfigureAwait(false);
        insertIndex = Math.Clamp(insertIndex, 0, siblings.Count);
        var ordered = siblings.ToList();
        ordered.Insert(insertIndex, entity);
        var userId = current.UserId;
        var now = clock.UtcNow;
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SetSortOrder(i * 10, userId, now);
        }
    }

    private async Task<bool> IsTenantMemberAsync(CancellationToken ct)
    {
        var p = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        return p.UserId != Guid.Empty;
    }

    private async Task<bool> SiblingNameAvailableAsync(Guid? parentId, string name, Guid? excludeId, CancellationToken ct)
    {
        var key = TaskCategory.NormalizeNameKey(name);
        var siblings = await db.TaskCategories.AsNoTracking()
            .Where(c => c.ParentCategoryId == parentId && !c.IsArchived)
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(ct).ConfigureAwait(false);
        return !siblings.Any(s => s.Id != excludeId && TaskCategory.NormalizeNameKey(s.Name) == key);
    }

    private async Task<int> DepthOfAsync(TaskCategory node, CancellationToken ct)
    {
        var depth = 1;
        var parentId = node.ParentCategoryId;
        while (parentId is { } pid)
        {
            depth++;
            var parent = await db.TaskCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == pid, ct).ConfigureAwait(false);
            if (parent is null)
            {
                break;
            }

            parentId = parent.ParentCategoryId;
        }

        return depth;
    }

    private async Task<int> SubtreeHeightAsync(Guid id, CancellationToken ct)
    {
        var children = await db.TaskCategories.AsNoTracking().Where(c => c.ParentCategoryId == id && !c.IsArchived).Select(c => c.Id).ToListAsync(ct).ConfigureAwait(false);
        if (children.Count == 0)
        {
            return 1;
        }

        var maxChild = 0;
        foreach (var childId in children)
        {
            maxChild = Math.Max(maxChild, await SubtreeHeightAsync(childId, ct).ConfigureAwait(false));
        }

        return 1 + maxChild;
    }

    private async Task<bool> IsDescendantAsync(Guid candidateDescendantId, Guid ancestorId, CancellationToken ct)
    {
        var walk = candidateDescendantId;
        for (var guard = 0; guard < TaskCategory.MaxDepth + 2; guard++)
        {
            var row = await db.TaskCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == walk, ct).ConfigureAwait(false);
            if (row is null || row.ParentCategoryId is null)
            {
                return false;
            }

            if (row.ParentCategoryId == ancestorId)
            {
                return true;
            }

            walk = row.ParentCategoryId.Value;
        }

        return false;
    }

    private static List<TaskCategoryTreeNodeDto> BuildTree(IReadOnlyList<TaskCategory> flat, Dictionary<Guid, int> taskCounts)
    {
        var byParent = flat.ToLookup(c => c.ParentCategoryId);
        List<TaskCategoryTreeNodeDto> Build(Guid? parentId) =>
            byParent[parentId].OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
                .Select(n =>
                {
                    var children = Build(n.Id);
                    var directTaskCount = taskCounts.TryGetValue(n.Id, out var count) ? count : 0;
                    var subtreeHasTasks = directTaskCount > 0 || children.Any(c => c.SubtreeHasTasks);
                    return new TaskCategoryTreeNodeDto(
                        n.Id,
                        n.ParentCategoryId,
                        n.Name,
                        n.Code,
                        n.IsActive,
                        n.AllowTaskCreation,
                        n.SortOrder,
                        directTaskCount,
                        subtreeHasTasks,
                        children);
                })
                .ToList();

        return Build(null);
    }

    private static TaskCategoryDto ToDto(TaskCategory c) => new(
        c.Id,
        c.ParentCategoryId,
        c.Name,
        c.Code,
        c.Description,
        c.SortOrder,
        c.IsActive,
        c.IsArchived,
        c.AllowTaskCreation,
        c.DefaultAssigneeUserId,
        c.DefaultWorkflowDefinitionId,
        c.DefaultPriority?.ToString(),
        c.Revision,
        c.UpdatedAt);
}