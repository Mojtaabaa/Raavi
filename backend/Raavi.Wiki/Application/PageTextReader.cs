using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>
/// Plain text of a page for AI/Prompt context, after <see cref="PageService.LoadAsync"/>.
/// Viewers get the published version; editors prefer the shared draft when one exists (Prompt Hub, AI, RAG ports).
/// </summary>
public sealed class PageTextReader(PageService pages, WikiDbContext db) : IPageTextReader
{
    public async Task<PageText?> ReadAsync(Guid contentId, CancellationToken cancellationToken)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess || loaded.Value.Node.ContentType != PageContentProvider.Type)
        {
            return null;
        }

        var node = loaded.Value.Node;
        if (node.Status is ContentStatus.Trashed or ContentStatus.Archived)
        {
            return null;
        }

        string? json;
        string title;
        Guid? updatedBy;
        DateTimeOffset? updatedAt;

        // Editors with an open shared draft see that text in AI / Prompt Hub (not the last published version).
        if (loaded.Value.Rights.CanEdit)
        {
            var draft = await db.Drafts.AsNoTracking()
                .Where(d => d.ContentId == node.Id)
                .Select(d => new { d.Title, d.ContentJson, d.UpdatedBy, d.UpdatedAt })
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (draft is not null)
            {
                json = draft.ContentJson;
                title = draft.Title;
                updatedBy = draft.UpdatedBy;
                updatedAt = draft.UpdatedAt;
            }
            else if (node.Status == ContentStatus.Draft)
            {
                return null;
            }
            else if (node.Status != ContentStatus.Current)
            {
                return null;
            }
            else
            {
                json = await db.PageVersions.AsNoTracking().Where(v => v.Id == node.CurrentVersionId).Select(v => v.ContentJson).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
                title = node.Title;
                updatedBy = node.UpdatedBy;
                updatedAt = node.UpdatedAt;
            }
        }
        else if (node.Status == ContentStatus.Current)
        {
            json = await db.PageVersions.AsNoTracking().Where(v => v.Id == node.CurrentVersionId).Select(v => v.ContentJson).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            title = node.Title;
            updatedBy = node.UpdatedBy;
            updatedAt = node.UpdatedAt;
        }
        else
        {
            return null;
        }

        var text = json is null ? string.Empty : RaaviDocument.Parse(json).PlainText;
        return new PageText(node.Id, title, loaded.Value.Space.Space.Key, text, loaded.Value.Space.Space.Name, node.CreatedBy, updatedAt ?? node.UpdatedAt, loaded.Value.Space.Space.Id);
    }
}
