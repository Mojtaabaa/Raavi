using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record RecentPageDto(Guid Id, string Title, string? Slug, string SpaceKey, string SpaceName, DateTimeOffset VisitedAt);

public sealed record MergeRecentPagesRequest(IReadOnlyList<Guid>? ContentIds);

/// <summary>Server-backed recent page visits (P1.01).</summary>
public sealed class RecentPageService(WikiDbContext db, WikiAuthorizer authz, ICurrentUser current, IClock clock)
{
    public const int MaxRecent = 12;

    public async Task<IReadOnlyList<RecentPageDto>> ListMineAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await (from v in db.UserRecentPageVisits.AsNoTracking()
                join n in db.Nodes.AsNoTracking() on v.ContentId equals n.Id
                where v.UserId == me && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type
                orderby v.VisitedAt descending
                select new { v, n }).Take(MaxRecent + 5).ToListAsync(ct).ConfigureAwait(false);
        var viewable = await authz.FilterViewableAsync(rows.Select(r => (r.n.Id, r.n.SpaceId)).ToList(), ct).ConfigureAwait(false);
        var visible = rows.Where(r => viewable.Contains(r.n.Id)).Take(MaxRecent).ToList();
        var spaceIds = visible.Select(r => r.n.SpaceId).Distinct().ToList();
        var spaces = await db.Spaces.AsNoTracking().Where(s => spaceIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct).ConfigureAwait(false);
        return visible
            .Where(r => spaces.ContainsKey(r.n.SpaceId))
            .Select(r => new RecentPageDto(
                r.n.Id, r.n.Title, r.n.Slug, spaces[r.n.SpaceId].Key, spaces[r.n.SpaceId].Name, r.v.VisitedAt))
            .ToList();
    }

    public async Task<Result> TouchAsync(Guid contentId, CancellationToken ct)
    {
        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(
            n => n.Id == contentId && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type,
            ct).ConfigureAwait(false);
        if (node is null)
        {
            return Result.Failure(WikiErrors.ContentNotFound);
        }

        var viewable = await authz.FilterViewableAsync([(node.Id, node.SpaceId)], ct).ConfigureAwait(false);
        if (!viewable.Contains(node.Id))
        {
            return Result.Failure(WikiErrors.ContentNotFound);
        }

        var me = current.UserId;
        var now = clock.UtcNow;
        var row = await db.UserRecentPageVisits.FirstOrDefaultAsync(v => v.UserId == me && v.ContentId == contentId, ct).ConfigureAwait(false);
        if (row is null)
        {
            db.UserRecentPageVisits.Add(UserRecentPageVisit.Create(me, contentId, now));
        }
        else
        {
            row.Touch(now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await TrimExcessAsync(me, ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<int>> MergeFromClientAsync(MergeRecentPagesRequest request, CancellationToken ct)
    {
        if (request.ContentIds is not { Count: > 0 })
        {
            return Result<int>.Success(0);
        }

        var me = current.UserId;
        var distinct = request.ContentIds.Distinct().Take(MaxRecent).ToList();
        var nodes = await db.Nodes.AsNoTracking()
            .Where(n => distinct.Contains(n.Id) && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type)
            .Select(n => new { n.Id, n.SpaceId })
            .ToListAsync(ct).ConfigureAwait(false);
        var viewable = await authz.FilterViewableAsync(nodes.Select(n => (n.Id, n.SpaceId)).ToList(), ct).ConfigureAwait(false);
        var allowed = nodes.Where(n => viewable.Contains(n.Id)).Select(n => n.Id).ToHashSet();
        var now = clock.UtcNow;
        var added = 0;
        foreach (var id in distinct.Where(allowed.Contains))
        {
            var row = await db.UserRecentPageVisits.FirstOrDefaultAsync(v => v.UserId == me && v.ContentId == id, ct).ConfigureAwait(false);
            if (row is null)
            {
                db.UserRecentPageVisits.Add(UserRecentPageVisit.Create(me, id, now));
                added++;
            }
            else
            {
                row.Touch(now);
            }
        }

        if (added > 0 || distinct.Count > 0)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await TrimExcessAsync(me, ct).ConfigureAwait(false);
        }

        return Result<int>.Success(added);
    }

    private async Task TrimExcessAsync(Guid userId, CancellationToken ct)
    {
        var extra = await db.UserRecentPageVisits.Where(v => v.UserId == userId)
            .OrderByDescending(v => v.VisitedAt)
            .Skip(MaxRecent)
            .ToListAsync(ct).ConfigureAwait(false);
        if (extra.Count == 0)
        {
            return;
        }

        db.UserRecentPageVisits.RemoveRange(extra);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}