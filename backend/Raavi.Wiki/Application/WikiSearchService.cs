using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Search;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record WikiSearchResult(
    Guid ContentId,
    Guid SpaceId,
    string SpaceKey,
    string Title,
    string Slug,
    ContentStatus Status,
    double Score);

public sealed record WikiSearchPage(IReadOnlyList<WikiSearchResult> Items, int Total, int Page, int PageSize);

/// <summary>Faceted filter options for <see cref="WikiSearchService.SearchAsync"/>.</summary>
public sealed record SearchFacets(
    Guid? AuthorId = null,
    DateTimeOffset? UpdatedAfter = null,
    DateTimeOffset? UpdatedBefore = null,
    string? ContentType = null,
    IReadOnlyList<string>? Labels = null);

/// <summary>
/// Full-text search with ACL enforcement (ADR-013).
/// When <see cref="IFullTextIndex"/> is registered (OpenSearch configured), delegates to it;
/// otherwise falls back to SQL LIKE search over published pages the caller may view.
/// </summary>
public sealed class WikiSearchService(
    WikiDbContext db,
    IViewableContentFilter acl,
    IFullTextIndex? index = null)
{
    private const int MaxTake = 100;

    public Task<WikiSearchPage> SearchAsync(
        string query,
        IReadOnlyList<string>? spaceKeys,
        int page,
        int pageSize,
        CancellationToken ct) =>
        SearchAsync(query, spaceKeys, page, pageSize, null, ct);

    public async Task<WikiSearchPage> SearchAsync(
        string query,
        IReadOnlyList<string>? spaceKeys,
        int page,
        int pageSize,
        SearchFacets? facets,
        CancellationToken ct)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxTake);
        page = Math.Max(1, page);
        var skip = (page - 1) * pageSize;
        var spaces = spaceKeys ?? [];

        if (index is not null && !string.IsNullOrWhiteSpace(query) && facets is null)
        {
            return await IndexSearchAsync(query, spaces, skip, pageSize, page, ct).ConfigureAwait(false);
        }

        return await SqlSearchAsync(query, spaces, skip, pageSize, page, facets, ct).ConfigureAwait(false);
    }

    private async Task<WikiSearchPage> IndexSearchAsync(
        string query,
        IReadOnlyList<string> spaces,
        int skip,
        int pageSize,
        int page,
        CancellationToken ct)
    {
        // Over-fetch to account for ACL removals (take 3× then trim).
        var page1 = await index!.SearchAsync(query, spaces, skip, pageSize * 3, ct).ConfigureAwait(false);
        if (page1.Hits.Count == 0)
        {
            return new WikiSearchPage([], 0, page, pageSize);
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

        return new WikiSearchPage(results, page1.Total, page, pageSize);
    }

    private async Task<WikiSearchPage> SqlSearchAsync(
        string query,
        IReadOnlyList<string> spaces,
        int skip,
        int pageSize,
        int page,
        SearchFacets? facets,
        CancellationToken ct)
    {
        var titleVariants = SearchText.TitleQueryVariants(query);

        var contentType = facets?.ContentType ?? PageContentProvider.Type;
        var q = db.Nodes.AsNoTracking()
            .Where(n => n.Status == ContentStatus.Current && n.ContentType == contentType);

        if (spaces.Count > 0)
        {
            var spaceIds = await db.Spaces.AsNoTracking()
                .Where(s => spaces.Contains(s.Key))
                .Select(s => s.Id)
                .ToListAsync(ct).ConfigureAwait(false);
            q = q.Where(n => spaceIds.Contains(n.SpaceId));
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
            return new WikiSearchPage([], total, page, pageSize);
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

        return new WikiSearchPage(items, total, page, pageSize);
    }
}
