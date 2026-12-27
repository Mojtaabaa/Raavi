using Microsoft.EntityFrameworkCore;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Plain text from non-deleted comments on a page, for full-text and smart-search indexes.</summary>
public static class CommentSearchText
{
    public const int MaxCommentsIndexed = 2000;

    public static async Task<(string Text, DateTimeOffset Activity)> ForPageAsync(WikiDbContext db, Guid contentId, CancellationToken cancellationToken)
    {
        var rows = await db.Comments.AsNoTracking()
            .Where(c => c.ContentId == contentId && c.DeletedAt == null)
            .OrderBy(c => c.CreatedAt)
            .Take(MaxCommentsIndexed)
            .Select(c => new { c.Excerpt, c.BodyJson, c.CreatedAt, c.EditedAt })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (rows.Count == 0)
        {
            return (string.Empty, DateTimeOffset.MinValue);
        }

        var activity = rows.Max(r => r.EditedAt ?? r.CreatedAt);
        var lines = new List<string>(rows.Count);
        foreach (var row in rows)
        {
            var line = row.Excerpt;
            if (string.IsNullOrWhiteSpace(line) && !string.IsNullOrEmpty(row.BodyJson))
            {
                line = RaaviDocument.Parse(row.BodyJson).PlainText;
            }

            if (!string.IsNullOrWhiteSpace(line))
            {
                lines.Add(line.Trim());
            }
        }

        return lines.Count == 0 ? (string.Empty, activity) : (string.Join('\n', lines), activity);
    }
}