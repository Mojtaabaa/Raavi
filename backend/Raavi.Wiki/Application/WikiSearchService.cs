using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Search;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record WikiSearchResult(
    Guid ContentId,
    Guid SpaceId,
    string SpaceKey,
    string Title,
    string Slug,
    ContentStatus Status,
    double Score);

public sealed record WikiTaskSearchResult(Guid TaskId, string DisplayNumber, Guid SpaceId, string SpaceKey, string Title, string Status);

public sealed record WikiSearchPage(
    IReadOnlyList<WikiSearchResult> Items,
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<WikiTaskSearchResult> Tasks);

/// <summary>Exact match on a page custom field value (field id → stored value; Select uses option id).</summary>
public sealed record CustomFieldFilter(string FieldId, string Value);

/// <summary>Faceted filter options for <see cref="WikiSearchService.SearchAsync"/>.</summary>
public sealed record SearchFacets(
    Guid? AuthorId = null,
    DateTimeOffset? UpdatedAfter = null,
    DateTimeOffset? UpdatedBefore = null,
    string? ContentType = null,
    IReadOnlyList<string>? Labels = null,
    IReadOnlyList<CustomFieldFilter>? CustomFields = null);

/// <summary>
/// Full-text search with ACL enforcement (ADR-013).
/// When <see cref="IFullTextIndex"/> is registered (OpenSearch configured), delegates to it;
/// otherwise falls back to SQL LIKE search over published pages the caller may view.
/// </summary>
public sealed class WikiSearchService(
    WikiDbContext db,
    IViewableContentFilter acl,
    WikiAuthorizer authz,
    TaskVisibilityService taskVisibility,
    TaskPermissionService taskPermissions,
    TaskCategoryAssignmentService categoryAssignment,
    ICurrentUser current,
    IFullTextIndex? index = null)
{
    private const int MaxTake = 100;
    private const int MaxTaskHits = 20;

    public Task<WikiSearchPage> SearchAsync(
        string query,
        IReadOnlyList<string>? spaceKeys,
        int page,
        int pageSize,
        CancellationToken ct) =>
        SearchAsync(query, spaceKeys, page, pageSize, null, null, ct);

    public async Task<WikiSearchPage> SearchAsync(
        string query,
        IReadOnlyList<string>? spaceKeys,
        int page,
        int pageSize,
        SearchFacets? facets,
        Guid? taskCategoryId,
        CancellationToken ct)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxTake);
        page = Math.Max(1, page);
        var skip = (page - 1) * pageSize;
        var spaces = spaceKeys ?? [];

        var useIndex = index is not null && !string.IsNullOrWhiteSpace(query) && facets is null;
        if (useIndex)
        {
            return await IndexSearchAsync(query, spaces, skip, pageSize, page, taskCategoryId, ct).ConfigureAwait(false);
        }

        return await SqlSearchAsync(query, spaces, skip, pageSize, page, facets, taskCategoryId, ct).ConfigureAwait(false);
    }

    private async Task<WikiSearchPage> IndexSearchAsync(
        string query,
        IReadOnlyList<string> spaces,
        int skip,
        int pageSize,
        int page,
        Guid? taskCategoryId,
        CancellationToken ct)
    {
        // Over-fetch to account for ACL removals (take 3× then trim).
        var page1 = await index!.SearchAsync(query, spaces, skip, pageSize * 3, ct).ConfigureAwait(false);
        if (page1.Hits.Count == 0)
        {
            var taskOnly = await SearchTasksAsync(query, spaces, taskCategoryId, ct).ConfigureAwait(false);
            return new WikiSearchPage([], 0, page, pageSize, taskOnly);
        }

        var ids = page1.Hits.Select(h => h.ContentId).Distinct().ToList();
        var viewable = await acl.FilterAsync(ids, ct).ConfigureAwait(false);
        var filtered = page1.Hits.Where(h => viewable.Contains(h.ContentId)).Take(pageSize).ToList();

        // Enrich with current status from DB (title may have changed since indexing).
        var dbNodes = await db.Nodes.AsNoTracking()
            .Where(n => ids.Contains(n.Id))
            .Select(n => new { n.Id, n.Title, n.Slug, n.Status })
            .ToDictionaryAsync(n => n.Id, ct).ConfigureAwait(false);

        var results = filtered.Select(h =>
        {
            dbNodes.TryGetValue(h.ContentId, out var node);
            return new WikiSearchResult(h.ContentId, h.SpaceId, h.SpaceKey,
                node?.Title ?? h.Title, node?.Slug ?? string.Empty, node?.Status ?? ContentStatus.Current, h.Score);
        }).ToList();

        var taskHits = await SearchTasksAsync(query, spaces, taskCategoryId, ct).ConfigureAwait(false);
        return new WikiSearchPage(results, page1.Total, page, pageSize, taskHits);
    }

    private async Task<WikiSearchPage> SqlSearchAsync(
        string query,
        IReadOnlyList<string> spaces,
        int skip,
        int pageSize,
        int page,
        SearchFacets? facets,
        Guid? taskCategoryId,
        CancellationToken ct)
    {
        var titleVariants = SearchText.TitleQueryVariants(query);

        var contentType = facets?.ContentType ?? PageContentProvider.Type;
        var q = db.Nodes.AsNoTracking()
            .Where(n => n.Status == ContentStatus.Current && n.ContentType == contentType);

        List<Guid> spaceIds = [];
        if (spaces.Count > 0)
        {
            spaceIds = await db.Spaces.AsNoTracking()
                .Where(s => spaces.Contains(s.Key))
                .Select(s => s.Id)
                .ToListAsync(ct).ConfigureAwait(false);
            q = q.Where(n => spaceIds.Contains(n.SpaceId));
        }

        if (facets?.CustomFields is { Count: > 0 })
        {
            var allowed = await ContentIdsMatchingCustomFieldsAsync(spaceIds, facets.CustomFields, ct).ConfigureAwait(false);
            if (allowed.Count == 0)
            {
                return new WikiSearchPage([], 0, page, pageSize, []);
            }

            q = q.Where(n => allowed.Contains(n.Id));
        }

        if (titleVariants.Count > 0)
        {
            q = q.Where(n => titleVariants.Any(v => n.Title.Contains(v))
                || db.Comments.Any(c => c.ContentId == n.Id && c.DeletedAt == null && titleVariants.Any(v => c.Excerpt.Contains(v))));
        }

        // Facets
        if (facets is not null)
        {
            if (facets.AuthorId.HasValue)
            {
                q = q.Where(n => n.CreatedBy == facets.AuthorId.Value);
            }

            if (facets.UpdatedAfter.HasValue)
            {
                q = q.Where(n => n.UpdatedAt >= facets.UpdatedAfter.Value);
            }

            if (facets.UpdatedBefore.HasValue)
            {
                q = q.Where(n => n.UpdatedAt <= facets.UpdatedBefore.Value);
            }

            if (facets.Labels is { Count: > 0 })
            {
                // Filter: content must have ALL of the given label names.
                foreach (var labelName in facets.Labels)
                {
                    var lbl = labelName;
                    q = q.Where(n => db.ContentLabels
                        .Any(cl => cl.ContentId == n.Id && db.Labels.Any(l => l.Id == cl.LabelId && l.Name == lbl)));
                }
            }
        }

        var total = await q.CountAsync(ct).ConfigureAwait(false);
        var nodes = await q.OrderByDescending(n => n.UpdatedAt)
            .Skip(skip).Take(pageSize)
            .Select(n => new { n.Id, n.SpaceId, n.Title, n.Slug, n.Status })
            .ToListAsync(ct).ConfigureAwait(false);

        if (nodes.Count == 0)
        {
            var emptyTasks = ShouldSearchTasks(facets, titleVariants.Count > 0, taskCategoryId is not null)
                ? await SearchTasksAsync(query, spaces.Count > 0 ? spaces : await SpaceKeysFromIdsAsync(spaceIds, ct).ConfigureAwait(false), taskCategoryId, ct).ConfigureAwait(false)
                : [];
            return new WikiSearchPage([], total, page, pageSize, emptyTasks);
        }

        var nodeIds = nodes.Select(n => n.Id).ToList();
        var viewable = await acl.FilterAsync(nodeIds, ct).ConfigureAwait(false);

        var spaceKeyMap = await db.Spaces.AsNoTracking()
            .Where(s => nodes.Select(n => n.SpaceId).Contains(s.Id))
            .Select(s => new { s.Id, s.Key })
            .ToDictionaryAsync(s => s.Id, s => s.Key, ct).ConfigureAwait(false);

        var items = nodes
            .Where(n => viewable.Contains(n.Id))
            .Select(n => new WikiSearchResult(
                n.Id, n.SpaceId,
                spaceKeyMap.GetValueOrDefault(n.SpaceId, string.Empty),
                n.Title, n.Slug, n.Status, 1.0))
            .ToList();

        var taskHits = ShouldSearchTasks(facets, titleVariants.Count > 0, taskCategoryId is not null)
            ? await SearchTasksAsync(query, spaces.Count > 0 ? spaces : await SpaceKeysFromIdsAsync(spaceIds, ct).ConfigureAwait(false), taskCategoryId, ct).ConfigureAwait(false)
            : [];
        return new WikiSearchPage(items, total, page, pageSize, taskHits);
    }

    private static bool ShouldSearchTasks(SearchFacets? facets, bool hasQuery, bool hasTaskCategory)
    {
        if (!hasQuery && !hasTaskCategory)
        {
            return false;
        }

        if (facets?.ContentType is { } contentType
            && !string.Equals(contentType, PageContentProvider.Type, StringComparison.Ordinal))
        {
            return false;
        }

        if (facets?.CustomFields is { Count: > 0 })
        {
            return false;
        }

        return true;
    }

    private async Task<List<string>> SpaceKeysFromIdsAsync(List<Guid> spaceIds, CancellationToken ct)
    {
        if (spaceIds.Count == 0)
        {
            return [];
        }

        return await db.Spaces.AsNoTracking()
            .Where(s => spaceIds.Contains(s.Id))
            .Select(s => s.Key)
            .ToListAsync(ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<WikiTaskSearchResult>> SearchTasksAsync(string query, IReadOnlyList<string> spaceKeys, Guid? taskCategoryId, CancellationToken ct)
    {
        var titleVariants = SearchText.TitleQueryVariants(query);
        var hasText = titleVariants.Count > 0;
        if (!hasText && taskCategoryId is null)
        {
            return [];
        }

        List<Guid> spaceIds = [];
        if (spaceKeys.Count > 0)
        {
            spaceIds = await db.Spaces.AsNoTracking()
                .Where(s => spaceKeys.Contains(s.Key))
                .Select(s => s.Id)
                .ToListAsync(ct).ConfigureAwait(false);
            if (spaceIds.Count == 0)
            {
                return [];
            }
        }

        var me = current.UserId;
        var q = taskVisibility.ApplyViewFilter(
            db.WorkTasks.AsNoTracking().Where(t => t.ArchivedAt == null),
            me);
        if (spaceIds.Count > 0)
        {
            q = q.Where(t => spaceIds.Contains(t.SpaceId));
        }

        if (taskCategoryId is { } rootCategory)
        {
            var subtree = await categoryAssignment.CollectSubtreeCategoryIdsAsync(rootCategory, ct).ConfigureAwait(false);
            if (subtree.Count == 0)
            {
                return [];
            }

            q = q.Where(t => t.PrimaryCategoryId != null && subtree.Contains(t.PrimaryCategoryId.Value));
        }

        if (hasText)
        {
            var numberQuery = query.Trim();
            int? taskNumber = null;
            if (numberQuery.StartsWith("TASK-", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(numberQuery.AsSpan(5), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var num))
            {
                taskNumber = num;
            }

            q = q.Where(t => titleVariants.Any(v => t.Title.Contains(v) || (t.Notes != null && t.Notes.Contains(v)))
                || (taskNumber != null && t.Number == taskNumber)
                || t.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) == numberQuery);
        }
        var rows = await q.OrderByDescending(t => t.UpdatedAt).Take(MaxTaskHits * 3).ToListAsync(ct).ConfigureAwait(false);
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
        var results = new List<WikiTaskSearchResult>();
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

            results.Add(new WikiTaskSearchResult(
                task.Id,
                TaskDisplayNumber.Format(task.Number),
                task.SpaceId,
                keyMap.GetValueOrDefault(task.SpaceId, string.Empty),
                task.Title,
                task.Status.ToString()));
            if (results.Count >= MaxTaskHits)
            {
                break;
            }
        }

        return results;
    }

    private async Task<HashSet<Guid>> ContentIdsMatchingCustomFieldsAsync(
        List<Guid> spaceIds,
        IReadOnlyList<CustomFieldFilter> filters,
        CancellationToken ct)
    {
        var schemaQuery = db.SpacePageFieldSchemas.AsNoTracking();
        if (spaceIds.Count > 0)
        {
            schemaQuery = schemaQuery.Where(s => spaceIds.Contains(s.SpaceId));
        }

        var columns = (await schemaQuery.ToListAsync(ct).ConfigureAwait(false))
            .SelectMany(s => s.Fields)
            .ToDictionary(f => f.Id, StringComparer.Ordinal);

        var nodeQuery = db.Nodes.AsNoTracking()
            .Where(n => n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type);
        if (spaceIds.Count > 0)
        {
            nodeQuery = nodeQuery.Where(n => spaceIds.Contains(n.SpaceId));
        }

        var rows = await (from row in db.ContentPageCustomFields.AsNoTracking()
                join n in nodeQuery on row.ContentId equals n.Id
                select row)
            .ToListAsync(ct).ConfigureAwait(false);

        HashSet<Guid>? set = null;
        foreach (var filter in filters)
        {
            if (!columns.TryGetValue(filter.FieldId, out var col))
            {
                return [];
            }

            var match = rows
                .Where(r => PageCustomFieldRules.MatchesFilter(col, r.Values, filter.Value))
                .Select(r => r.ContentId)
                .ToHashSet();
            set = set is null ? match : [.. set.Intersect(match)];
            if (set.Count == 0)
            {
                return set;
            }
        }

        return set ?? [];
    }
}
