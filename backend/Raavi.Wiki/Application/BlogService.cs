using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record BlogPostSummaryDto(
    Guid Id, string SpaceKey, string Title, string Slug, ContentStatus Status,
    Guid CreatedBy, string? CreatedByName, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    bool Featured, int Version);

public sealed record BlogPostDto(
    Guid Id, Guid SpaceId, string SpaceKey, string SpaceName, string Title, string Slug,
    ContentStatus Status, JsonElement? Body, int Version, bool Featured,
    Guid CreatedBy, string? CreatedByName, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    int Revision, ContentRightsDto Rights);

public sealed record CreateBlogPostRequest(string Title, JsonElement? Body, bool? Featured = null);

public sealed record UpdateBlogPostRequest(string Title, JsonElement? Body, bool? Featured = null);

/// <summary>Blog posts: chronological feed of articles in a space, sharing the versioned content pipeline.</summary>
public sealed class BlogService(
    WikiDbContext db,
    WikiAuthorizer authz,
    SpaceService spaces,
    ContentProviderRegistry providers,
    IPrincipalDirectory directory,
    ICurrentUser current,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<BlogPostSummaryDto>>> ListAsync(string spaceKey, int page, int pageSize, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<IReadOnlyList<BlogPostSummaryDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        var spaceId = space.Space.Id;
        var rows = await db.Nodes.AsNoTracking()
            .Where(n => n.SpaceId == spaceId && n.ContentType == BlogPostContentProvider.Type && n.Status != ContentStatus.Trashed)
            .OrderByDescending(n => n.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new { n.Id, n.Title, n.Slug, n.Status, CreatedBy = (Guid?)n.CreatedBy, n.CreatedAt, n.UpdatedAt, n.CurrentVersionId })
            .ToListAsync(ct).ConfigureAwait(false);

        var ids = rows.Select(r => r.Id).ToList();
        var metas = await db.BlogMeta.AsNoTracking().Where(m => ids.Contains(m.ContentId))
            .ToDictionaryAsync(m => m.ContentId, m => m.Featured, ct).ConfigureAwait(false);
        var versions = await db.PageVersions.AsNoTracking()
            .Where(v => ids.Contains(v.ContentId))
            .GroupBy(v => v.ContentId).Select(g => new { ContentId = g.Key, Max = g.Max(v => v.VersionNumber) })
            .ToDictionaryAsync(x => x.ContentId, x => x.Max, ct).ConfigureAwait(false);

        var authorIds = rows.Where(r => r.CreatedBy is not null).Select(r => r.CreatedBy!.Value).Distinct().ToList();
        var names = await directory.GetUserNamesAsync(authorIds, ct).ConfigureAwait(false);

        var result = rows.Select(r => new BlogPostSummaryDto(
            r.Id, spaceKey, r.Title, r.Slug, r.Status,
            r.CreatedBy ?? Guid.Empty, r.CreatedBy is { } uid ? names.GetValueOrDefault(uid) : null,
            r.CreatedAt, r.UpdatedAt,
            metas.GetValueOrDefault(r.Id),
            versions.GetValueOrDefault(r.Id)
        )).ToList();

        return Result<IReadOnlyList<BlogPostSummaryDto>>.Success(result);
    }

    public async Task<Result<BlogPostDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var node = await db.Nodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == id && n.ContentType == BlogPostContentProvider.Type, ct).ConfigureAwait(false);
        if (node is null || node.Status == ContentStatus.Trashed)
        {
            return Result<BlogPostDto>.Failure(WikiErrors.ContentNotFound);
        }

        var spaceEntity = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == node.SpaceId, ct).ConfigureAwait(false);
        var space = spaceEntity is null ? null : await spaces.LoadAsync(spaceEntity.Key, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<BlogPostDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var provider = providers.Get(BlogPostContentProvider.Type);
        var rights = await authz.GetContentRightsAsync(node, space, provider, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<BlogPostDto>.Failure(WikiErrors.ContentNotFound);
        }

        var version = node.CurrentVersionId.HasValue
            ? await db.PageVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == node.CurrentVersionId.Value, ct).ConfigureAwait(false)
            : null;
        var meta = await db.BlogMeta.AsNoTracking().FirstOrDefaultAsync(m => m.ContentId == id, ct).ConfigureAwait(false);
        var authorName = (await directory.GetUserNamesAsync([node.CreatedBy], ct).ConfigureAwait(false)).GetValueOrDefault(node.CreatedBy);

        JsonElement? body = null;
        if (version?.ContentJson is { } json)
        {
            body = JsonDocument.Parse(json).RootElement;
        }

        return Result<BlogPostDto>.Success(new BlogPostDto(
            node.Id, node.SpaceId, space.Space.Key, space.Space.Name, node.Title, node.Slug, node.Status,
            body, version?.VersionNumber ?? 0, meta?.Featured ?? false,
            node.CreatedBy, authorName, node.CreatedAt, node.UpdatedAt,
            node.Revision, ToRightsDto(rights)));
    }

    public async Task<Result<BlogPostDto>> CreateAsync(string spaceKey, CreateBlogPostRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<BlogPostDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var spaceRights = space;
        if (!spaceRights.CanWrite(Raavi.Application.Abstractions.Authorization.PermissionAction.Create))
        {
            return Result<BlogPostDto>.Failure(WikiErrors.Forbidden);
        }

        var now = clock.UtcNow;
        var userId = current.UserId;
        var node = ContentNode.Create(spaceRights.Space.Id, null, BlogPostContentProvider.Type, request.Title, 0, userId, now);
        db.Nodes.Add(node);
        db.ContentGovernance.Add(ContentGovernance.CreateForNew(node.Id, userId, node.Status, now));
        db.Closure.Add(ContentClosure.Link(node.Id, node.Id, 0));

        var doc = request.Body.HasValue
            ? RaaviDocument.Parse(request.Body.Value.GetRawText())
            : RaaviDocument.Empty;
        var version = PageVersion.Create(node.Id, 1, node.Title, doc, null, userId, now);
        db.PageVersions.Add(version);
        db.VersionContributors.Add(PageVersionContributor.Create(version.Id, userId));
        node.RecordVersion(version, userId, now);

        var meta = BlogMeta.Create(spaceRights.Space.TenantId, node.Id);
        if (request.Featured == true)
        {
            meta.Featured = true;
        }

        db.BlogMeta.Add(meta);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return await GetAsync(node.Id, ct).ConfigureAwait(false);
    }

    private static ContentRightsDto ToRightsDto(ContentRights r) =>
        new(r.CanEdit, r.CanCreateChild, r.CanMove, r.CanArchive, r.CanDelete, r.CanRestrict, r.CanPublish, r.CanApprove, r.CanComment, r.CanModerateComments);
}
