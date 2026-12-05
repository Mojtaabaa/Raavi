using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record FavoritePageDto(
    Guid Id,
    string Title,
    string? Slug,
    string SpaceKey,
    string SpaceName,
    DateTimeOffset FavoritedAt);

public sealed record MergeFavoritePagesRequest(IReadOnlyList<Guid>? ContentIds);

/// <summary>Server-backed page favorites (P1.05).</summary>
public sealed class PageFavoriteService(WikiDbContext db, WikiAuthorizer authz, ICurrentUser current, IClock clock)
{
    public const int MaxFavorites = 48;

    public async Task<IReadOnlyList<FavoritePageDto>> ListMineAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await (from f in db.ContentPageFavorites.AsNoTracking()
                join n in db.Nodes.AsNoTracking() on f.ContentId equals n.Id
                where f.UserId == me && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type
                orderby f.CreatedAt descending
                select new { f, n }).Take(MaxFavorites + 10).ToListAsync(ct).ConfigureAwait(false);
        var viewable = await authz.FilterViewableAsync(rows.Select(r => (r.n.Id, r.n.SpaceId)).ToList(), ct).ConfigureAwait(false);
        var visible = rows.Where(r => viewable.Contains(r.n.Id)).Take(MaxFavorites).ToList();
        var spaceIds = visible.Select(r => r.n.SpaceId).Distinct().ToList();
        var spaces = await db.Spaces.AsNoTracking().Where(s => spaceIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct).ConfigureAwait(false);
        return visible
            .Where(r => spaces.ContainsKey(r.n.SpaceId))
            .Select(r => new FavoritePageDto(
                r.n.Id, r.n.Title, r.n.Slug, spaces[r.n.SpaceId].Key, spaces[r.n.SpaceId].Name, r.f.CreatedAt))
            .ToList();
    }

    public async Task<Result<bool>> SetFavoriteAsync(Guid contentId, bool on, CancellationToken ct)
    {
        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(
            n => n.Id == contentId && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type,
            ct).ConfigureAwait(false);
        if (node is null)
        {
            return Result<bool>.Failure(WikiErrors.ContentNotFound);
        }

        var viewable = await authz.FilterViewableAsync([(node.Id, node.SpaceId)], ct).ConfigureAwait(false);
        if (!viewable.Contains(node.Id))
        {
            return Result<bool>.Failure(WikiErrors.ContentNotFound);
        }

        var me = current.UserId;
        var existing = await db.ContentPageFavorites.FirstOrDefaultAsync(f => f.UserId == me && f.ContentId == contentId, ct).ConfigureAwait(false);
        if (on)
        {
            if (existing is not null)
            {
                return Result<bool>.Success(true);
            }

            var count = await db.ContentPageFavorites.CountAsync(f => f.UserId == me, ct).ConfigureAwait(false);
            if (count >= MaxFavorites)
            {
                return Result<bool>.Failure(new Error("favorite.limit", "Favorite page limit reached.", ErrorKind.Conflict));
            }

            db.ContentPageFavorites.Add(ContentPageFavorite.Create(me, contentId, clock.UtcNow));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<bool>.Success(true);
        }

        if (existing is not null)
        {
            db.ContentPageFavorites.Remove(existing);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<bool>.Success(false);
    }

    public async Task<Result<int>> MergeFromClientAsync(IReadOnlyList<Guid> contentIds, CancellationToken ct)
    {
        if (contentIds.Count == 0)
        {
            return Result<int>.Success(0);
        }

        var me = current.UserId;
        var distinct = contentIds.Distinct().Take(MaxFavorites).ToList();
        var nodes = await db.Nodes.AsNoTracking()
            .Where(n => distinct.Contains(n.Id) && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type)
            .Select(n => new { n.Id, n.SpaceId })
            .ToListAsync(ct).ConfigureAwait(false);
        var viewable = await authz.FilterViewableAsync(nodes.Select(n => (n.Id, n.SpaceId)).ToList(), ct).ConfigureAwait(false);
        var allowed = nodes.Where(n => viewable.Contains(n.Id)).Select(n => n.Id).ToList();
        var existing = await db.ContentPageFavorites.Where(f => f.UserId == me).Select(f => f.ContentId).ToListAsync(ct).ConfigureAwait(false);
        var existingSet = existing.ToHashSet();
        var added = 0;
        foreach (var id in allowed)
        {
            if (existingSet.Count >= MaxFavorites)
            {
                break;
            }

            if (existingSet.Contains(id))
            {
                continue;
            }

            db.ContentPageFavorites.Add(ContentPageFavorite.Create(me, id, clock.UtcNow));
            existingSet.Add(id);
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<int>.Success(added);
    }
}