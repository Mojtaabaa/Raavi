using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Common;
using Raavi.Wiki.Configuration;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed class PublicSearchService(
    WikiDbContext db,
    IPublicReadAuthorizer authorizer,
    IOptions<PublicDocumentationOptions> options)
{
    private const int CandidateLimit = 200;

    public async Task<Result<PublicSearchResultDto>> SearchAsync(string spaceKey, string? query, int? limit, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return Result<PublicSearchResultDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var q = (query ?? string.Empty).Trim();
        if (q.Length is < 2 or > 200 || q.Any(char.IsControl))
        {
            return Result<PublicSearchResultDto>.Success(new PublicSearchResultDto([]));
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Key == spaceKey, ct).ConfigureAwait(false);
        if (space is null || space.Status != SpaceStatus.Active)
        {
            return Result<PublicSearchResultDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var portal = await db.SpacePublicPortals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == space.Id, ct).ConfigureAwait(false);
        if (portal is null || !portal.Enabled || !portal.ShowSearch)
        {
            return Result<PublicSearchResultDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var take = Math.Clamp(limit ?? 20, 1, 50);
        var publicIds = (await authorizer.GetPublicPageIdsInSpaceAsync(space.Id, ct).ConfigureAwait(false)).ToHashSet();
        if (publicIds.Count == 0)
        {
            return Result<PublicSearchResultDto>.Success(new PublicSearchResultDto([]));
        }

        var variants = SearchText.TitleQueryVariants(q);
        var tokens = SearchText.Normalize(q).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var titleRows = await db.Nodes.AsNoTracking()
            .Where(n => n.SpaceId == space.Id && n.Status == ContentStatus.Current && publicIds.Contains(n.Id) && variants.Any(v => n.Title.Contains(v)))
            .OrderByDescending(n => n.UpdatedAt)
            .Take(take)
            .Select(n => new { n.Title, n.Slug })
            .ToListAsync(ct).ConfigureAwait(false);

        var hits = new Dictionary<string, PublicSearchHitDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in titleRows)
        {
            hits[row.Slug] = new PublicSearchHitDto(row.Title, row.Slug, Snippet(row.Title, tokens));
        }

        if (hits.Count < take && tokens.Length > 0)
        {
            var nodes = await db.Nodes.AsNoTracking()
                .Where(n => n.SpaceId == space.Id && n.Status == ContentStatus.Current && publicIds.Contains(n.Id) && n.CurrentVersionId != null)
                .OrderByDescending(n => n.UpdatedAt)
                .Take(CandidateLimit)
                .Select(n => new { n.Id, n.Title, n.Slug, n.CurrentVersionId })
                .ToListAsync(ct).ConfigureAwait(false);

            foreach (var n in nodes)
            {
                if (hits.ContainsKey(n.Slug) || hits.Count >= take)
                {
                    continue;
                }

                var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == n.CurrentVersionId).Select(v => v.ContentJson).FirstOrDefaultAsync(ct).ConfigureAwait(false);
                if (json is null)
                {
                    continue;
                }

                var plain = RaaviDocument.Parse(json).PlainText;
                if (!BodyMatches(plain, tokens))
                {
                    continue;
                }

                hits[n.Slug] = new PublicSearchHitDto(n.Title, n.Slug, Snippet(plain, tokens));
            }
        }

        return Result<PublicSearchResultDto>.Success(new PublicSearchResultDto(hits.Values.Take(take).ToList()));
    }

    private static bool BodyMatches(string text, string[] tokens)
    {
        var normalized = SearchText.Normalize(text);
        foreach (var t in tokens)
        {
            if (!normalized.Contains(t, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static string Snippet(string text, string[] tokens, int length = 220)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = SearchText.Normalize(text);
        var index = -1;
        foreach (var t in tokens)
        {
            var i = normalized.IndexOf(t, StringComparison.Ordinal);
            if (i >= 0 && (index < 0 || i < index))
            {
                index = i;
            }
        }

        if (index < 0)
        {
            index = 0;
        }

        var start = Math.Max(0, index - length / 4);
        var slice = text.Length <= length ? text : text.Substring(start, Math.Min(length, text.Length - start)).Trim();
        if (start > 0)
        {
            slice = "…" + slice;
        }

        if (start + length < text.Length)
        {
            slice += "…";
        }

        return slice;
    }
}
