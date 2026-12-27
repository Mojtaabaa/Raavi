using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed class MigratedPageResolver(
    WikiDbContext db,
    IPermissionEvaluator authz,
    ITenantUrlResolver urls,
    ITenantContext tenant) : IMigratedPageResolver
{
    private static readonly Error NotFound = new("migrated_page.not_found", "No migrated page was found for that Confluence id.", ErrorKind.NotFound);

    public Task<Result<MigratedPageInfo>> ResolveBySourceAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken) =>
        ResolveCoreAsync(sourceSystem, sourceContentId, requireView: true, cancellationToken);

    public Task<Result<MigratedPageInfo>> ResolveBySourceForIntegrationAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken) =>
        ResolveCoreAsync(sourceSystem, sourceContentId, requireView: false, cancellationToken);

    public async Task<Result<MigratedPageInfo>> ResolveByConfluenceUrlForIntegrationAsync(
        string pageUrl,
        string? preferredSourceSystem,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pageUrl))
        {
            return Result<MigratedPageInfo>.Failure(new Error("migrated_page.invalid", "A Confluence page URL is required.", ErrorKind.Validation));
        }

        if (TryExtractConfluenceContentId(pageUrl, out var contentId))
        {
            if (!string.IsNullOrWhiteSpace(preferredSourceSystem))
            {
                var preferred = await ResolveCoreAsync(preferredSourceSystem, contentId, requireView: false, cancellationToken).ConfigureAwait(false);
                if (preferred.IsSuccess)
                {
                    return preferred;
                }
            }

            var any = await ResolveBySourceIdOnlyAsync(contentId, cancellationToken).ConfigureAwait(false);
            return any is not null
                ? Result<MigratedPageInfo>.Success(any)
                : Result<MigratedPageInfo>.Failure(NotFound);
        }

        if (TryParseDisplayPath(pageUrl, out var spaceKey, out var title))
        {
            var byTitle = await ResolveBySpaceTitleAsync(spaceKey, title, cancellationToken).ConfigureAwait(false);
            if (byTitle is not null)
            {
                return Result<MigratedPageInfo>.Success(byTitle);
            }
        }

        return Result<MigratedPageInfo>.Failure(NotFound);
    }

    private async Task<MigratedPageInfo?> ResolveBySourceIdOnlyAsync(string sourceContentId, CancellationToken cancellationToken)
    {
        var row = await (
            from n in db.Nodes.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on n.SpaceId equals s.Id
            where n.SourceId == sourceContentId
                  && n.SourceSystem != null
                  && n.SourceSystem.StartsWith("confluence:")
                  && n.ContentType == "page"
            select new { n.Id, n.Title, s.Key }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? null : await MapInfoAsync(row.Id, row.Key, row.Title, cancellationToken).ConfigureAwait(false);
    }

    private async Task<MigratedPageInfo?> ResolveBySpaceTitleAsync(string spaceKey, string title, CancellationToken cancellationToken)
    {
        var row = await (
            from n in db.Nodes.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on n.SpaceId equals s.Id
            where s.Key == spaceKey && n.Title == title && n.ContentType == "page"
            select new { n.Id, n.Title, s.Key }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? null : await MapInfoAsync(row.Id, row.Key, row.Title, cancellationToken).ConfigureAwait(false);
    }

    private async Task<MigratedPageInfo> MapInfoAsync(Guid id, string spaceKey, string title, CancellationToken cancellationToken)
    {
        var baseUrl = await urls.GetCanonicalUrlAsync(tenant.Tenant.TenantId, cancellationToken).ConfigureAwait(false);
        var canonical = baseUrl is null
            ? string.Empty
            : $"{baseUrl.ToString().TrimEnd('/')}/spaces/{spaceKey}/pages/{id:D}";
        return new MigratedPageInfo(id, spaceKey, title, canonical);
    }

    private static bool TryExtractConfluenceContentId(string pageUrl, out string contentId)
    {
        contentId = string.Empty;
        if (!Uri.TryCreate(pageUrl.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (TryQuery(uri, "pageId", out var pageId) && pageId.All(char.IsDigit))
        {
            contentId = pageId;
            return true;
        }

        var pathMatch = Regex.Match(
            uri.AbsolutePath,
            @"/(?:wiki/)?spaces/[^/]+/pages/(\d+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (pathMatch.Success)
        {
            contentId = pathMatch.Groups[1].Value;
            return true;
        }

        return false;
    }

    private static bool TryParseDisplayPath(string pageUrl, out string spaceKey, out string title)
    {
        spaceKey = string.Empty;
        title = string.Empty;
        if (!Uri.TryCreate(pageUrl.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        const string display = "/display/";
        var path = uri.AbsolutePath;
        var di = path.IndexOf(display, StringComparison.OrdinalIgnoreCase);
        if (di < 0)
        {
            return false;
        }

        var rest = path[(di + display.Length)..];
        var slash = rest.IndexOf('/');
        if (slash < 0)
        {
            return false;
        }

        spaceKey = Uri.UnescapeDataString(rest[..slash].Replace('+', ' '));
        title = Uri.UnescapeDataString(rest[(slash + 1)..].Replace('+', ' '));
        return spaceKey.Length > 0 && title.Length > 0;
    }

    private static bool TryQuery(Uri uri, string name, out string value)
    {
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var eq = part.IndexOf('=');
            var key = eq < 0 ? part : part[..eq];
            if (!string.Equals(Uri.UnescapeDataString(key), name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            value = eq < 0 ? string.Empty : Uri.UnescapeDataString(part[(eq + 1)..].Replace('+', ' '));
            return value.Length > 0;
        }

        value = string.Empty;
        return false;
    }

    private async Task<Result<MigratedPageInfo>> ResolveCoreAsync(string sourceSystem, string sourceContentId, bool requireView, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || string.IsNullOrWhiteSpace(sourceContentId))
        {
            return Result<MigratedPageInfo>.Failure(new Error("migrated_page.invalid", "Source system and content id are required.", ErrorKind.Validation));
        }

        var row = await (
            from n in db.Nodes.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on n.SpaceId equals s.Id
            where n.SourceSystem == sourceSystem && n.SourceId == sourceContentId && n.ContentType == "page"
            select new { n.Id, n.Title, s.Key }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return Result<MigratedPageInfo>.Failure(NotFound);
        }

        if (requireView)
        {
            var decision = await authz.AuthorizeAsync(new ResourceRef(PermissionScope.Content, ContentId: row.Id, ContentType: "page"), PermissionAction.View, cancellationToken).ConfigureAwait(false);
            if (!decision.IsAllowed)
            {
                return Result<MigratedPageInfo>.Failure(NotFound);
            }
        }

        return Result<MigratedPageInfo>.Success(await MapInfoAsync(row.Id, row.Key, row.Title, cancellationToken).ConfigureAwait(false));
    }
}