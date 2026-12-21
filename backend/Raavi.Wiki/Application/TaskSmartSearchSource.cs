using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Common;
using Raavi.Application.Abstractions.Identity;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Task keyword search for smart search / ask UI (wiki module implementation).</summary>
public sealed class TaskSmartSearchSource(
    WikiDbContext db,
    WikiAuthorizer authz,
    TaskVisibilityService taskVisibility,
    TaskPermissionService taskPermissions,
    TaskCategoryAssignmentService categoryAssignment,
    ICurrentUser current) : ITaskSmartSearchSource
{
    public async Task<IReadOnlyList<TaskSmartSearchHit>> SearchAsync(string query, string? spaceKey, Guid? categoryId, int take, CancellationToken ct)
    {
        take = Math.Clamp(take, 1, 20);
        var titleVariants = SearchText.TitleQueryVariants(query);
        if (titleVariants.Count == 0)
        {
            return [];
        }

        List<Guid> spaceIds = [];
        if (!string.IsNullOrWhiteSpace(spaceKey))
        {
            var key = spaceKey.Trim();
            var id = await db.Spaces.AsNoTracking()
                .Where(s => s.Key == key)
                .Select(s => s.Id)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (id == Guid.Empty)
            {
                return [];
            }

            spaceIds = [id];
        }

        var me = current.UserId;
        var q = taskVisibility.ApplyViewFilter(
            db.WorkTasks.AsNoTracking().Where(t => t.ArchivedAt == null),
            me);
        if (spaceIds.Count > 0)
        {
            q = q.Where(t => spaceIds.Contains(t.SpaceId));
        }

        if (categoryId is { } rootCategory)
        {
            var subtree = await categoryAssignment.CollectSubtreeCategoryIdsAsync(rootCategory, ct).ConfigureAwait(false);
            if (subtree.Count == 0)
            {
                return [];
            }

            q = q.Where(t => t.PrimaryCategoryId != null && subtree.Contains(t.PrimaryCategoryId.Value));
        }

        q = q.Where(t => titleVariants.Any(v => t.Title.Contains(v) || (t.Notes != null && t.Notes.Contains(v))));
        var rows = await q.OrderByDescending(t => t.UpdatedAt).Take(take * 3).ToListAsync(ct).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return [];
        }

        var parents = await taskPermissions.CategoryAncestorsAsync(ct).ConfigureAwait(false);
        var grants = await taskPermissions.GetGrantsAsync(ct).ConfigureAwait(false);
        var rightsCache = new Dictionary<Guid, SpaceRights>();
        var keyMap = await db.Spaces.AsNoTracking()
            .Where(s => rows.Select(r => r.SpaceId).Distinct().Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Key, ct).ConfigureAwait(false);
        var tokens = titleVariants;
        var results = new List<TaskSmartSearchHit>();
        foreach (var task in rows)
        {
            if (!rightsCache.TryGetValue(task.SpaceId, out var spaceRights))
            {
                var spaceEntity = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == task.SpaceId, ct).ConfigureAwait(false);
                spaceRights = await authz.GetSpaceRightsAsync(spaceEntity, ct).ConfigureAwait(false);
                rightsCache[task.SpaceId] = spaceRights;
            }

            if (!TaskPermissionService.CanViewTask(grants, task, spaceRights, parents))
            {
                continue;
            }

            var snippet = Snippet(task.Title, task.Notes, tokens);
            var score = Score(task.Title, task.Notes, tokens, query);
            results.Add(new TaskSmartSearchHit(
                task.Id,
                TaskDisplayNumber.Format(task.Number),
                task.Title,
                keyMap.GetValueOrDefault(task.SpaceId, string.Empty),
                snippet,
                score));
            if (results.Count >= take)
            {
                break;
            }
        }

        return results;
    }

    private static double Score(string title, string? notes, IReadOnlyList<string> tokens, string raw)
    {
        var t = title.ToUpperInvariant();
        var n = (notes ?? string.Empty).ToUpperInvariant();
        var hit = 0.0;
        foreach (var tok in tokens)
        {
            var u = tok.ToUpperInvariant();
            if (t.Contains(u, StringComparison.Ordinal))
            {
                hit += 2;
            }

            if (n.Contains(u, StringComparison.Ordinal))
            {
                hit += 1;
            }
        }

        if (title.Contains(raw.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            hit += 1;
        }

        return hit;
    }

    private static string Snippet(string title, string? notes, IReadOnlyList<string> tokens)
    {
        var src = string.IsNullOrWhiteSpace(notes) ? title : notes;
        if (src.Length <= 160)
        {
            return src;
        }

        foreach (var tok in tokens)
        {
            var i = src.IndexOf(tok, StringComparison.OrdinalIgnoreCase);
            if (i >= 0)
            {
                var start = Math.Max(0, i - 40);
                var len = Math.Min(160, src.Length - start);
                var piece = src.Substring(start, len).Trim();
                return start > 0 ? "…" + piece : piece;
            }
        }

        return src[..160].TrimEnd() + "…";
    }
}