using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Wiki.Configuration;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Security;

public sealed class PublicReadAuthorizer(WikiDbContext db, IOptions<PublicDocumentationOptions> options) : IPublicReadAuthorizer
{
    public Task<bool> IsTenantFeatureEnabledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(options.Value.Enabled);

    public async Task<bool> CanReadPageAsync(Guid contentId, CancellationToken cancellationToken = default)
    {
        if (!options.Value.Enabled)
        {
            return false;
        }

        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == contentId, cancellationToken).ConfigureAwait(false);
        if (node is null || node.Status != ContentStatus.Current || node.CurrentVersionId is null)
        {
            return false;
        }

        if (!options.Value.SimplePublicPages)
        {
            var portal = await db.SpacePublicPortals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == node.SpaceId, cancellationToken).ConfigureAwait(false);
            if (portal is null || !portal.Enabled)
            {
                return false;
            }
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == node.SpaceId, cancellationToken).ConfigureAwait(false);
        if (space is null || space.Status != SpaceStatus.Active)
        {
            return false;
        }

        var settings = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == contentId, cancellationToken).ConfigureAwait(false);
        if (settings is null || !settings.IsPublic)
        {
            return false;
        }

        return options.Value.SimplePublicPages
            || !await HasViewRestrictionsBlockingPublicAsync(contentId, cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> ViewRestrictionsBlockPublicAsync(Guid contentId, CancellationToken cancellationToken = default) =>
        options.Value.SimplePublicPages
            ? Task.FromResult(false)
            : HasViewRestrictionsBlockingPublicAsync(contentId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetPublicPageIdsInSpaceAsync(Guid spaceId, CancellationToken cancellationToken = default)
    {
        if (!options.Value.Enabled)
        {
            return [];
        }

        if (!options.Value.SimplePublicPages)
        {
            var portal = await db.SpacePublicPortals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == spaceId, cancellationToken).ConfigureAwait(false);
            if (portal is null || !portal.Enabled)
            {
                return [];
            }
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == spaceId, cancellationToken).ConfigureAwait(false);
        if (space is null || space.Status != SpaceStatus.Active)
        {
            return [];
        }

        var candidates = await (from s in db.PagePublicSettings.AsNoTracking()
                                join n in db.Nodes.AsNoTracking() on new { s.TenantId, Id = s.Id } equals new { n.TenantId, n.Id }
                                where s.SpaceId == spaceId && s.IsPublic && n.Status == ContentStatus.Current && n.CurrentVersionId != null
                                select n.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (options.Value.SimplePublicPages)
        {
            return candidates;
        }

        var visible = new List<Guid>(candidates.Count);
        foreach (var id in candidates)
        {
            if (!await HasViewRestrictionsBlockingPublicAsync(id, cancellationToken).ConfigureAwait(false))
            {
                visible.Add(id);
            }
        }

        return visible;
    }

    /// <summary>Any View restriction on ancestor-or-self blocks anonymous readers (no principal can match).</summary>
    internal async Task<bool> HasViewRestrictionsBlockingPublicAsync(Guid contentId, CancellationToken cancellationToken)
    {
        return await (from cl in db.Closure.AsNoTracking()
                      join r in db.Restrictions.AsNoTracking() on cl.AncestorId equals r.ContentId
                      where cl.DescendantId == contentId && r.Kind == RestrictionKind.View
                      select r.Id).AnyAsync(cancellationToken).ConfigureAwait(false);
    }
}
