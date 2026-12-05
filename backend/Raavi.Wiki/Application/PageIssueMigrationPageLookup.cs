using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Resolves imported page titles for Jira link import when no user session is present (Hangfire / migration).</summary>
public sealed class PageIssueMigrationPageLookup(WikiDbContext db) : IPageIssueMigrationPageLookup
{
    public async Task<PageIssueMigrationPage?> TryGetAsync(Guid contentId, CancellationToken cancellationToken)
    {
        var row = await (
                from n in db.Nodes.AsNoTracking()
                join s in db.Spaces.AsNoTracking() on n.SpaceId equals s.Id
                where n.Id == contentId
                      && n.ContentType == PageContentProvider.Type
                      && n.Status != ContentStatus.Trashed
                      && n.Status != ContentStatus.Archived
                select new PageIssueMigrationPage(n.Id, n.Title, s.Key, n.SpaceId))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return row;
    }
}