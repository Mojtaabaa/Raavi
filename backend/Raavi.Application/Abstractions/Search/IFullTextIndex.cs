namespace Raavi.Application.Abstractions.Search;

/// <summary>A single page hit from the full-text index.</summary>
public sealed record FullTextHit(Guid ContentId, Guid SpaceId, string Title, string SpaceKey, double Score);

/// <summary>Pagination container for full-text search results (before ACL filtering).</summary>
public sealed record FullTextPage(IReadOnlyList<FullTextHit> Hits, int Total);

/// <summary>
/// Tenant-scoped full-text index (ADR-013). Implementations: OpenSearch (production), SQL LIKE (fallback / on-premises).
/// The caller is responsible for ACL filtering after receiving hits — the index is never an authority on permissions.
/// </summary>
public interface IFullTextIndex
{
    /// <summary>Index or update a page. Called when a page is published.</summary>
    Task IndexAsync(Guid contentId, Guid spaceId, string spaceKey, string title, string body, CancellationToken ct);

    /// <summary>Remove a page from the index. Called when a page is trashed or purged.</summary>
    Task RemoveAsync(Guid contentId, CancellationToken ct);

    /// <summary>Query. Returns raw hits; caller must apply ACL. <paramref name="spaceKeys"/> filters to those spaces when non-empty.</summary>
    Task<FullTextPage> SearchAsync(string query, IReadOnlyList<string> spaceKeys, int skip, int take, CancellationToken ct);
}
