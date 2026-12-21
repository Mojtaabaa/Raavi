using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Loads task RBAC grants for the current wiki actor without depending on <see cref="WikiAuthorizer"/>.</summary>
public sealed class TaskPrincipalGrantsResolver(WikiDbContext db, WikiActor actor, IPrincipalDirectory directory)
{
    private TaskPrincipalGrants? _grants;
    private Dictionary<Guid, Guid?>? _categoryParent;

    public async Task<TaskPrincipalGrants> GetGrantsAsync(CancellationToken ct)
    {
        if (_grants is not null)
        {
            return _grants;
        }

        if (!actor.IsAuthenticated)
        {
            _grants = TaskPrincipalGrants.Empty;
            return _grants;
        }

        var principal = await directory.GetPrincipalAsync(actor.UserId, actor.IsBackground, ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            _grants = TaskPrincipalGrants.Empty;
            return _grants;
        }

        if (principal.IsTenantAdministrator)
        {
            _grants = TaskPrincipalGrants.TenantAdmin;
            return _grants;
        }

        var assignments = await db.TaskPrincipalRoleAssignments.AsNoTracking()
            .Where(a => a.UserId == principal.UserId)
            .ToListAsync(ct).ConfigureAwait(false);
        if (assignments.Count == 0)
        {
            _grants = TaskPrincipalGrants.Empty;
            return _grants;
        }

        var customIds = assignments.Where(a => a.CustomRoleId is not null).Select(a => a.CustomRoleId!.Value).Distinct().ToList();
        var customRoles = customIds.Count == 0
            ? new Dictionary<Guid, TaskCustomRole>()
            : await db.TaskCustomRoles.AsNoTracking().Where(r => customIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct).ConfigureAwait(false);

        var tenant = new HashSet<string>(StringComparer.Ordinal);
        var subtrees = new List<(Guid RootId, HashSet<string> Permissions)>();

        foreach (var a in assignments)
        {
            var perms = TaskPermissionService.ResolvePermissions(a, customRoles);
            if (a.Scope == TaskRoleScope.Tenant)
            {
                tenant.UnionWith(perms);
            }
            else if (a.CategoryId is { } root)
            {
                subtrees.Add((root, new HashSet<string>(perms, StringComparer.Ordinal)));
            }
        }

        _grants = new TaskPrincipalGrants(false, tenant, subtrees);
        return _grants;
    }

    public async Task<IReadOnlyDictionary<Guid, Guid?>> CategoryAncestorsAsync(CancellationToken ct)
    {
        if (_categoryParent is not null)
        {
            return _categoryParent;
        }

        _categoryParent = await db.TaskCategories.AsNoTracking()
            .Select(c => new { c.Id, c.ParentCategoryId })
            .ToDictionaryAsync(c => c.Id, c => c.ParentCategoryId, ct).ConfigureAwait(false);
        return _categoryParent;
    }
}