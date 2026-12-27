using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public static class TaskAssignmentSources
{
    public const string Manual = "Manual";
    public const string CategoryDirect = "CategoryDirect";
    public const string CategoryInherited = "CategoryInherited";
    public const string Unassigned = "Unassigned";
}

public sealed record TaskCategoryAssignmentRequest(string SpaceKey, Guid CategoryId, Guid? ManualAssigneeUserId);

public sealed record TaskCategoryAssignmentPreviewDto(
    Guid CategoryId,
    IReadOnlyList<string> CategoryPath,
    Guid? AssigneeUserId,
    string? AssigneeName,
    string AssignmentSource,
    Guid? SourceCategoryId,
    bool InheritedFromParent,
    string? DefaultPriority,
    Guid? DefaultWorkflowDefinitionId);

public sealed class TaskCategoryAssignmentService(
    WikiDbContext db,
    SpaceService spaces,
    WikiAuthorizer authz,
    IPrincipalDirectory directory)
{
    private static readonly Error Forbidden = new("task_category.forbidden", "You do not have permission.", ErrorKind.Forbidden);
    private static readonly Error Inactive = new("task_category.inactive", "This category cannot be used for new tasks.", ErrorKind.Validation);

    public async Task<Result<TaskCategoryAssignmentPreviewDto>> PreviewAsync(TaskCategoryAssignmentRequest body, CancellationToken ct)
    {
        if (body.CategoryId == Guid.Empty)
        {
            return Result<TaskCategoryAssignmentPreviewDto>.Failure(new Error("task_category.invalid", "Category is required.", ErrorKind.Validation));
        }

        var space = await spaces.LoadAsync(body.SpaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskCategoryAssignmentPreviewDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!await IsTenantMemberAsync(ct).ConfigureAwait(false))
        {
            return Result<TaskCategoryAssignmentPreviewDto>.Failure(Forbidden);
        }

        var chain = await LoadActiveChainAsync(body.CategoryId, ct).ConfigureAwait(false);
        if (chain is null)
        {
            return Result<TaskCategoryAssignmentPreviewDto>.Failure(TaskCategoryService.NotFound);
        }

        if (!IsSelectableForCreation(chain))
        {
            return Result<TaskCategoryAssignmentPreviewDto>.Failure(Inactive);
        }

        var selected = chain[^1];
        var path = chain.Select(c => c.Name).ToList();
        if (body.ManualAssigneeUserId is { } manualPreview)
        {
            var manualErr = await EnsureEligibleAssigneeAsync(space, manualPreview, ct).ConfigureAwait(false);
            if (manualErr is not null)
            {
                return Result<TaskCategoryAssignmentPreviewDto>.Failure(manualErr);
            }

            var manualName = await ResolveUserNameAsync(manualPreview, ct).ConfigureAwait(false);
            return Result<TaskCategoryAssignmentPreviewDto>.Success(new TaskCategoryAssignmentPreviewDto(
                selected.Id,
                path,
                manualPreview,
                manualName,
                TaskAssignmentSources.Manual,
                selected.Id,
                false,
                selected.DefaultPriority?.ToString(),
                selected.DefaultWorkflowDefinitionId));
        }

        var (assigneeId, source, sourceNodeId, inherited) = await ResolveAssigneeInternalAsync(space, chain, null, ct).ConfigureAwait(false);
        string? assigneeName = null;
        if (assigneeId is { } uid)
        {
            assigneeName = await ResolveUserNameAsync(uid, ct).ConfigureAwait(false);
        }

        return Result<TaskCategoryAssignmentPreviewDto>.Success(new TaskCategoryAssignmentPreviewDto(
            selected.Id,
            path,
            assigneeId,
            assigneeName,
            source,
            sourceNodeId,
            inherited,
            selected.DefaultPriority?.ToString(),
            selected.DefaultWorkflowDefinitionId));
    }

    /// <summary>Validates category for task create/update; returns null when OK.</summary>
    public async Task<Error?> ValidateCategoryForTaskAsync(Guid categoryId, CancellationToken ct)
    {
        var chain = await LoadActiveChainAsync(categoryId, ct).ConfigureAwait(false);
        if (chain is null)
        {
            return TaskCategoryService.NotFound;
        }

        return IsSelectableForCreation(chain) ? null : Inactive;
    }

    /// <summary>Nearest non-null <see cref="TaskCategory.DefaultWorkflowDefinitionId"/> walking from leaf to root.</summary>
    public async Task<Guid?> ResolveDefaultWorkflowDefinitionIdAsync(Guid categoryId, CancellationToken ct)
    {
        var chain = await LoadActiveChainAsync(categoryId, ct).ConfigureAwait(false);
        if (chain is null)
        {
            return null;
        }

        for (var i = chain.Count - 1; i >= 0; i--)
        {
            if (chain[i].DefaultWorkflowDefinitionId is { } wf)
            {
                return wf;
            }
        }

        return null;
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> BuildCategoryPathsAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken ct)
    {
        if (categoryIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<string>>();
        }

        var rows = await db.TaskCategories.AsNoTracking()
            .Where(c => !c.IsArchived)
            .Select(c => new { c.Id, c.ParentCategoryId, c.Name })
            .ToListAsync(ct).ConfigureAwait(false);
        var byId = rows.ToDictionary(r => r.Id);
        var result = new Dictionary<Guid, IReadOnlyList<string>>();
        foreach (var id in categoryIds.Distinct())
        {
            if (!byId.ContainsKey(id))
            {
                continue;
            }

            var path = new List<string>();
            var walk = id;
            var guard = 0;
            while (byId.TryGetValue(walk, out var node) && guard++ < TaskCategory.MaxDepth + 2)
            {
                path.Insert(0, node.Name);
                if (node.ParentCategoryId is not { } parent)
                {
                    break;
                }

                walk = parent;
            }

            result[id] = path;
        }

        return result;
    }

    public async Task<IReadOnlySet<Guid>> CollectSubtreeCategoryIdsAsync(Guid rootCategoryId, CancellationToken ct)
    {
        var rows = await db.TaskCategories.AsNoTracking()
            .Where(c => !c.IsArchived)
            .Select(c => new { c.Id, c.ParentCategoryId })
            .ToListAsync(ct).ConfigureAwait(false);
        var childrenByParent = rows
            .Where(r => r.ParentCategoryId is not null)
            .GroupBy(r => r.ParentCategoryId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());
        if (!rows.Any(r => r.Id == rootCategoryId))
        {
            return new HashSet<Guid>();
        }

        var set = new HashSet<Guid> { rootCategoryId };
        var queue = new Queue<Guid>();
        queue.Enqueue(rootCategoryId);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!childrenByParent.TryGetValue(id, out var kids))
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

    public async Task<(Guid? AssigneeId, Error? Error)> ResolveForCreateAsync(
        SpaceRights space,
        Guid categoryId,
        Guid? manualAssigneeId,
        CancellationToken ct)
    {
        var chain = await LoadActiveChainAsync(categoryId, ct).ConfigureAwait(false);
        if (chain is null)
        {
            return (null, TaskCategoryService.NotFound);
        }

        if (!IsSelectableForCreation(chain))
        {
            return (null, Inactive);
        }

        if (manualAssigneeId is { } manual)
        {
            var manualErr = await EnsureEligibleAssigneeAsync(space, manual, ct).ConfigureAwait(false);
            return manualErr is null ? (manual, null) : (null, manualErr);
        }

        var (assigneeId, _, _, _) = await ResolveAssigneeInternalAsync(space, chain, null, ct).ConfigureAwait(false);
        if (assigneeId is { } resolved && await EnsureEligibleAssigneeAsync(space, resolved, ct).ConfigureAwait(false) is { } resolvedErr)
        {
            return (null, resolvedErr);
        }

        return (assigneeId, null);
    }

    private async Task<string?> ResolveUserNameAsync(Guid userId, CancellationToken ct)
    {
        var names = await directory.GetUserNamesAsync([userId], ct).ConfigureAwait(false);
        return names.GetValueOrDefault(userId);
    }

    private async Task<(Guid? AssigneeId, string Source, Guid? SourceCategoryId, bool Inherited)> ResolveAssigneeInternalAsync(
        SpaceRights space,
        List<TaskCategory> chain,
        Guid? manualAssigneeUserId,
        CancellationToken ct)
    {
        if (manualAssigneeUserId is { } manual)
        {
            var err = await EnsureEligibleAssigneeAsync(space, manual, ct).ConfigureAwait(false);
            if (err is not null)
            {
                return (null, TaskAssignmentSources.Unassigned, null, false);
            }

            return (manual, TaskAssignmentSources.Manual, chain[^1].Id, false);
        }

        var selectedId = chain[^1].Id;
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var node = chain[i];
            if (node.DefaultAssigneeUserId is not { } candidate)
            {
                continue;
            }

            if (await EnsureEligibleAssigneeAsync(space, candidate, ct).ConfigureAwait(false) is null)
            {
                var inherited = node.Id != selectedId;
                var source = inherited ? TaskAssignmentSources.CategoryInherited : TaskAssignmentSources.CategoryDirect;
                return (candidate, source, node.Id, inherited);
            }
        }

        return (null, TaskAssignmentSources.Unassigned, null, false);
    }

    private async Task<Error?> EnsureEligibleAssigneeAsync(SpaceRights space, Guid userId, CancellationToken ct)
    {
        var principal = await directory.GetPrincipalAsync(userId, fresh: false, ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return TaskService.AssigneeInvalid;
        }

        if (!(await authz.GetSpaceRightsAsync(space.Space, principal, ct).ConfigureAwait(false)).CanView)
        {
            return TaskService.AssigneeNoAccess;
        }

        return null;
    }

    private async Task<bool> IsTenantMemberAsync(CancellationToken ct)
    {
        var p = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        return p.UserId != Guid.Empty;
    }

    private async Task<List<TaskCategory>?> LoadActiveChainAsync(Guid categoryId, CancellationToken ct)
    {
        var byId = await db.TaskCategories.AsNoTracking().Where(c => !c.IsArchived).ToDictionaryAsync(c => c.Id, ct).ConfigureAwait(false);
        if (!byId.TryGetValue(categoryId, out var leaf))
        {
            return null;
        }

        var chain = new List<TaskCategory> { leaf };
        var guard = 0;
        var parentId = leaf.ParentCategoryId;
        while (parentId is { } pid && guard++ < TaskCategory.MaxDepth + 2)
        {
            if (!byId.TryGetValue(pid, out var parent))
            {
                break;
            }

            chain.Insert(0, parent);
            parentId = parent.ParentCategoryId;
        }

        return chain;
    }

    private static bool IsSelectableForCreation(IReadOnlyList<TaskCategory> chain) =>
        chain.All(c => c.IsActive && !c.IsArchived && c.AllowTaskCreation);
}