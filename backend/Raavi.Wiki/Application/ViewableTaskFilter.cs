using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Identity;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed class ViewableTaskFilter(
    WikiDbContext db,
    WikiAuthorizer authz,
    TaskVisibilityService visibility,
    TaskPermissionService permissions,
    TaskCategoryAssignmentService categoryAssignment,
    ICurrentUser current) : IViewableTaskFilter
{
    public async Task<IReadOnlySet<Guid>> FilterAsync(IReadOnlyCollection<Guid> taskIds, CancellationToken cancellationToken)
    {
        if (taskIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var me = current.UserId;
        var rows = await visibility.ApplyViewFilter(
                db.WorkTasks.AsNoTracking().Where(t => taskIds.Contains(t.Id) && t.ArchivedAt == null),
                me)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var parents = await permissions.CategoryAncestorsAsync(cancellationToken).ConfigureAwait(false);
        var grants = await permissions.GetGrantsAsync(cancellationToken).ConfigureAwait(false);
        var rightsCache = new Dictionary<Guid, SpaceRights>();
        var allowed = new HashSet<Guid>();
        foreach (var task in rows)
        {
            if (!rightsCache.TryGetValue(task.SpaceId, out var spaceRights))
            {
                var spaceEntity = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == task.SpaceId, cancellationToken).ConfigureAwait(false);
                spaceRights = await authz.GetSpaceRightsAsync(spaceEntity, cancellationToken).ConfigureAwait(false);
                rightsCache[task.SpaceId] = spaceRights;
            }

            if (TaskPermissionService.CanViewTask(grants, task, spaceRights, parents))
            {
                allowed.Add(task.Id);
            }
        }

        return allowed;
    }

    public async Task<IReadOnlySet<Guid>> FilterByCategorySubtreeAsync(IReadOnlyCollection<Guid> taskIds, Guid rootCategoryId, CancellationToken cancellationToken)
    {
        if (taskIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var subtree = await categoryAssignment.CollectSubtreeCategoryIdsAsync(rootCategoryId, cancellationToken).ConfigureAwait(false);
        if (subtree.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var ids = await db.WorkTasks.AsNoTracking()
            .Where(t => taskIds.Contains(t.Id) && t.PrimaryCategoryId != null && subtree.Contains(t.PrimaryCategoryId.Value))
            .Select(t => t.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ids.ToHashSet();
    }
}