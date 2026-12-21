using Raavi.Application.Abstractions.Authorization;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Effective task RBAC for the current principal (assignments + tenant admin).</summary>
public sealed class TaskPermissionService(TaskPrincipalGrantsResolver grantResolver)
{
    public Task<TaskPrincipalGrants> GetGrantsAsync(CancellationToken ct) => grantResolver.GetGrantsAsync(ct);

    public async Task<bool> HasAsync(string permission, Guid? categoryId, CancellationToken ct)
    {
        var g = await GetGrantsAsync(ct).ConfigureAwait(false);
        return g.Has(permission, categoryId, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    public async Task<bool> CanManageCategoryAsync(Guid categoryId, CancellationToken ct)
    {
        var g = await GetGrantsAsync(ct).ConfigureAwait(false);
        if (g.IsTenantAdministrator)
        {
            return true;
        }

        if (g.TenantPermissions.Contains(TaskPermissions.CategoryManage))
        {
            return true;
        }

        var ancestors = await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false);
        return g.SubtreeGrants.Any(s =>
            s.Permissions.Contains(TaskPermissions.CategoryManage)
            && IsUnderCategory(categoryId, s.RootCategoryId, ancestors));
    }

    public async Task<bool> CanManageCategoriesAtTenantAsync(CancellationToken ct)
    {
        var g = await GetGrantsAsync(ct).ConfigureAwait(false);
        return g.IsTenantAdministrator || g.TenantPermissions.Contains(TaskPermissions.CategoryManage);
    }

    public async Task<bool> CanManageRolesAsync(CancellationToken ct)
    {
        var g = await GetGrantsAsync(ct).ConfigureAwait(false);
        return g.IsTenantAdministrator || g.TenantPermissions.Contains(TaskPermissions.RoleManage);
    }

    public static bool CanDeleteTask(TaskPrincipalGrants grants, WorkTask task, SpaceRights space, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (grants.IsTenantAdministrator)
        {
            return true;
        }

        if (space.CanWrite(PermissionAction.Delete) || space.CanWrite(PermissionAction.Edit))
        {
            return true;
        }

        return grants.Has(TaskPermissions.Delete, task.PrimaryCategoryId, categoryParent);
    }

    public static bool CanExportTasks(TaskPrincipalGrants grants, SpaceRights space, Guid? categoryId, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (!space.CanView)
        {
            return false;
        }

        if (grants.IsTenantAdministrator || space.CanWrite(PermissionAction.Edit) || space.CanWrite(PermissionAction.Delete))
        {
            return true;
        }

        return grants.Has(TaskPermissions.Export, categoryId, categoryParent);
    }

    internal static IReadOnlySet<string> ResolvePermissions(TaskPrincipalRoleAssignment a, Dictionary<Guid, TaskCustomRole> customRoles)
    {
        if (a.RoleKind == TaskRoleKind.Builtin && a.BuiltinRoleKey is { } key
            && TaskBuiltinRoles.PermissionSets.TryGetValue(key, out var set))
        {
            return set;
        }

        if (a.RoleKind == TaskRoleKind.Custom && a.CustomRoleId is { } id && customRoles.TryGetValue(id, out var role))
        {
            return role.Permissions;
        }

        return new HashSet<string>(StringComparer.Ordinal);
    }

    public async Task<bool> CanDeleteTaskAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        var grants = await GetGrantsAsync(ct).ConfigureAwait(false);
        return CanDeleteTask(grants, task, space, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    public async Task<bool> CanExportForSpaceAsync(SpaceRights space, CancellationToken ct)
    {
        var grants = await GetGrantsAsync(ct).ConfigureAwait(false);
        return CanExportTasks(grants, space, null, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    public async Task<bool> CanEditTaskAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        var grants = await GetGrantsAsync(ct).ConfigureAwait(false);
        return CanEditTask(grants, task, space, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    public async Task<bool> CanCreateInSpaceAsync(SpaceRights space, Guid? primaryCategoryId, CancellationToken ct)
    {
        var grants = await GetGrantsAsync(ct).ConfigureAwait(false);
        return CanCreateTask(grants, space, primaryCategoryId, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    public async Task<bool> CanViewTaskAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        var grants = await GetGrantsAsync(ct).ConfigureAwait(false);
        return CanViewTask(grants, task, space, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    /// <summary>Category ids the principal may view via subtree grants (empty when none).</summary>
    public Task<IReadOnlyDictionary<Guid, Guid?>> CategoryAncestorsAsync(CancellationToken ct) =>
        grantResolver.CategoryAncestorsAsync(ct);

    public async Task<HashSet<Guid>> GetViewScopedCategoryIdsAsync(CancellationToken ct)
    {
        var g = await GetGrantsAsync(ct).ConfigureAwait(false);
        if (g.IsTenantAdministrator || g.TenantPermissions.Contains(TaskPermissions.View))
        {
            return [];
        }

        var roots = g.SubtreeGrants
            .Where(s => s.Permissions.Contains(TaskPermissions.View))
            .Select(s => s.RootCategoryId)
            .Distinct()
            .ToList();
        if (roots.Count == 0)
        {
            return [];
        }

        var parent = await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false);
        var children = new Dictionary<Guid, List<Guid>>();
        foreach (var (id, p) in parent)
        {
            if (p is not { } pid)
            {
                continue;
            }

            if (!children.TryGetValue(pid, out var list))
            {
                list = [];
                children[pid] = list;
            }

            list.Add(id);
        }

        var result = new HashSet<Guid>();
        foreach (var root in roots)
        {
            var stack = new Stack<Guid>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var walk = stack.Pop();
                if (!result.Add(walk))
                {
                    continue;
                }

                if (children.TryGetValue(walk, out var kids))
                {
                    foreach (var kid in kids)
                    {
                        stack.Push(kid);
                    }
                }
            }
        }

        return result;
    }

    public static bool CanViewTask(TaskPrincipalGrants grants, WorkTask task, SpaceRights space, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (!space.CanView)
        {
            return false;
        }

        if (grants.IsTenantAdministrator || space.CanWrite(PermissionAction.Edit))
        {
            return true;
        }

        return grants.Has(TaskPermissions.View, task.PrimaryCategoryId, categoryParent);
    }

    public static bool CanEditTask(TaskPrincipalGrants grants, WorkTask task, SpaceRights space, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (grants.IsTenantAdministrator || space.CanWrite(PermissionAction.Edit))
        {
            return true;
        }

        return grants.Has(TaskPermissions.Edit, task.PrimaryCategoryId, categoryParent);
    }

    public static bool CanCreateTask(TaskPrincipalGrants grants, SpaceRights space, Guid? primaryCategoryId, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (grants.IsTenantAdministrator || space.CanWrite(PermissionAction.Edit))
        {
            return true;
        }

        return grants.Has(TaskPermissions.Create, primaryCategoryId, categoryParent);
    }

    public async Task<bool> CanAssignTaskAsync(WorkTask task, SpaceRights space, CancellationToken ct)
    {
        var grants = await GetGrantsAsync(ct).ConfigureAwait(false);
        return CanAssignTask(grants, task, space, await grantResolver.CategoryAncestorsAsync(ct).ConfigureAwait(false));
    }

    public static bool CanAssignTask(TaskPrincipalGrants grants, WorkTask task, SpaceRights space, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (CanEditTask(grants, task, space, categoryParent))
        {
            return true;
        }

        return grants.Has(TaskPermissions.Assign, task.PrimaryCategoryId, categoryParent);
    }

    private static bool IsUnderCategory(Guid categoryId, Guid rootCategoryId, IReadOnlyDictionary<Guid, Guid?> parentById)
    {
        var walk = categoryId;
        var guard = 0;
        while (guard++ < TaskCategory.MaxDepth + 2)
        {
            if (walk == rootCategoryId)
            {
                return true;
            }

            if (!parentById.TryGetValue(walk, out var parent) || parent is not { } p)
            {
                return false;
            }

            walk = p;
        }

        return false;
    }
}

public sealed class TaskPrincipalGrants
{
    public static readonly TaskPrincipalGrants Empty = new(false, new HashSet<string>(StringComparer.Ordinal), []);
    public static readonly TaskPrincipalGrants TenantAdmin = new(true, new HashSet<string>(TaskPermissions.AllKeys, StringComparer.Ordinal), []);

    public TaskPrincipalGrants(bool isTenantAdministrator, IReadOnlySet<string> tenantPermissions, IReadOnlyList<(Guid RootCategoryId, HashSet<string> Permissions)> subtreeGrants)
    {
        IsTenantAdministrator = isTenantAdministrator;
        TenantPermissions = tenantPermissions;
        SubtreeGrants = subtreeGrants;
    }

    public bool IsTenantAdministrator { get; }

    public IReadOnlySet<string> TenantPermissions { get; }

    public IReadOnlyList<(Guid RootCategoryId, HashSet<string> Permissions)> SubtreeGrants { get; }

    public bool Has(string permission, Guid? categoryId, IReadOnlyDictionary<Guid, Guid?> categoryParent)
    {
        if (IsTenantAdministrator)
        {
            return true;
        }

        if (TenantPermissions.Contains(permission))
        {
            return true;
        }

        if (categoryId is not { } cid)
        {
            return false;
        }

        return SubtreeGrants.Any(s => s.Permissions.Contains(permission) && IsUnder(s.RootCategoryId, cid, categoryParent));
    }

    private static bool IsUnder(Guid root, Guid categoryId, IReadOnlyDictionary<Guid, Guid?> parentById)
    {
        var walk = categoryId;
        var guard = 0;
        while (guard++ < TaskCategory.MaxDepth + 2)
        {
            if (walk == root)
            {
                return true;
            }

            if (!parentById.TryGetValue(walk, out var parent) || parent is not { } p)
            {
                return false;
            }

            walk = p;
        }

        return false;
    }
}