using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Search;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Refreshes OpenSearch (when configured) with published page text plus comment bodies.</summary>
public sealed class WikiPageSearchIndexService(WikiDbContext db, IFullTextIndex? index = null)
{
    public async Task RefreshAsync(Guid contentId, CancellationToken cancellationToken)
    {
        if (index is null)
        {
            return;
        }

        var node = await db.Nodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == contentId && n.ContentType == PageContentProvider.Type && n.Status == ContentStatus.Current && n.CurrentVersionId != null, cancellationToken)
            .ConfigureAwait(false);
        if (node is null)
        {
            return;
        }

        var json = await db.PageVersions.AsNoTracking()
            .Where(v => v.Id == node.CurrentVersionId)
            .Select(v => v.ContentJson)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var spaceKey = await db.Spaces.AsNoTracking().Where(s => s.Id == node.SpaceId).Select(s => s.Key).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? string.Empty;
        var body = json is null ? string.Empty : EditorSchema.Current.PlainText(RaaviDocument.Parse(json).Doc);
        var (comments, _) = await CommentSearchText.ForPageAsync(db, contentId, cancellationToken).ConfigureAwait(false);
        var merged = string.IsNullOrEmpty(comments) ? body : string.IsNullOrEmpty(body) ? comments : body + "\n\n" + comments;
        await index.IndexAsync(node.Id, node.SpaceId, spaceKey, ContentNode.NormalizeTitle(node.Title), merged, cancellationToken).ConfigureAwait(false);
    }
}