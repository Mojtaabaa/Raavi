using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Features;
using Raavi.Application.Abstractions.Identity;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record FavoriteWhiteboardDto(
    Guid Id,
    string Title,
    string SpaceKey,
    string SpaceName,
    DateTimeOffset FavoritedAt);

public sealed record MeFavoritesDto(
    IReadOnlyList<FavoritePageDto> Pages,
    IReadOnlyList<FavoriteWhiteboardDto> Whiteboards);

/// <summary>Aggregated favorites hub (P1.05).</summary>
public sealed class UserFavoritesService(
    PageFavoriteService pages,
    WikiDbContext db,
    WikiAuthorizer authz,
    ICurrentUser current,
    IRaaviFeatureGate features)
{
    public const int MaxWhiteboardFavorites = 48;

    public async Task<MeFavoritesDto> GetMineAsync(CancellationToken ct)
    {
        var pageList = await pages.ListMineAsync(ct).ConfigureAwait(false);
        if (!await features.IsEnabledAsync(RaaviFeatures.Whiteboards, ct).ConfigureAwait(false))
        {
            return new MeFavoritesDto(pageList, []);
        }

        var boardList = await ListFavoriteWhiteboardsAsync(ct).ConfigureAwait(false);
        return new MeFavoritesDto(pageList, boardList);
    }

    private async Task<IReadOnlyList<FavoriteWhiteboardDto>> ListFavoriteWhiteboardsAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var viewable = await authz.ViewableSpaceIdsAsync(ct).ConfigureAwait(false);
        if (viewable.Count == 0)
        {
            return [];
        }

        var rows = await (from f in db.WhiteboardFavorites.AsNoTracking()
                join b in db.Whiteboards.AsNoTracking() on f.WhiteboardId equals b.Id
                where f.UserId == me && b.ArchivedAt == null && viewable.Contains(b.SpaceId)
                orderby f.CreatedAt descending
                select new { f, b }).Take(MaxWhiteboardFavorites + 10).ToListAsync(ct).ConfigureAwait(false);

        var spaceIds = rows.Select(r => r.b.SpaceId).Distinct().ToList();
        var spaces = await db.Spaces.AsNoTracking().Where(s => spaceIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct).ConfigureAwait(false);

        return rows
            .Where(r => spaces.ContainsKey(r.b.SpaceId))
            .Take(MaxWhiteboardFavorites)
            .Select(r => new FavoriteWhiteboardDto(
                r.b.Id,
                r.b.Title,
                spaces[r.b.SpaceId].Key,
                spaces[r.b.SpaceId].Name,
                r.f.CreatedAt))
            .ToList();
    }
}