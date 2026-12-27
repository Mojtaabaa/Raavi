using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Caching;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Configuration;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.Application;

public sealed class PublicDocumentationService(
    WikiDbContext db,
    IPublicReadAuthorizer authorizer,
    ITenantCache cache,
    IClock clock,
    PublicAttachmentTokenService attachmentTokens,
    PublicPreviewTokenService previewTokens,
    IOptions<PublicDocumentationOptions> options)
{
    private static readonly TimeSpan PageTtl = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan NavTtl = TimeSpan.FromMinutes(2);

    public async Task<Result<IReadOnlyList<PublicSpaceListItemDto>>> ListSpacesAsync(CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return Result<IReadOnlyList<PublicSpaceListItemDto>>.Success([]);
        }

        var rows = await (from p in db.SpacePublicPortals.AsNoTracking()
                          join s in db.Spaces.AsNoTracking() on new { p.TenantId, Id = p.Id } equals new { s.TenantId, s.Id }
                          where p.Enabled && s.Status == SpaceStatus.Active
                          orderby s.Name
                          select new PublicSpaceListItemDto(s.Key, s.Name, s.Description)).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<PublicSpaceListItemDto>>.Success(rows);
    }

    public async Task<Result<PublicPortalConfigDto>> GetPortalConfigAsync(string spaceKey, CancellationToken ct)
    {
        var loaded = await LoadPortalAsync(spaceKey, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<PublicPortalConfigDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var (space, portal) = loaded.Value;
        return Result<PublicPortalConfigDto>.Success(ToPortalDto(space, portal));
    }

    public async Task<Result<IReadOnlyList<PublicNavNodeDto>>> GetNavigationAsync(string spaceKey, CancellationToken ct)
    {
        var loaded = await LoadPortalAsync(spaceKey, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<IReadOnlyList<PublicNavNodeDto>>.Failure(PublicDocumentationErrors.NotFound);
        }

        var (space, portal) = loaded.Value;
        return Result<IReadOnlyList<PublicNavNodeDto>>.Success(await cache.GetOrCreateAsync(
            PublicDocumentationCacheKeys.Navigation(space.Key, portal.PortalRevision),
            async token =>
            {
                var publicIds = (await authorizer.GetPublicPageIdsInSpaceAsync(space.Id, token).ConfigureAwait(false)).ToHashSet();
                var nodes = await db.Nodes.AsNoTracking()
                    .Where(n => n.SpaceId == space.Id && n.Status == ContentStatus.Current && publicIds.Contains(n.Id))
                    .OrderBy(n => n.Position).ThenBy(n => n.Title)
                    .Select(n => new { n.Id, n.ParentId, n.Title, n.Slug })
                    .ToListAsync(token).ConfigureAwait(false);
                return BuildTree(nodes.Select(n => (n.Id, n.ParentId, n.Title, n.Slug)).ToList(), parentId: null);
            },
            NavTtl,
            ct).ConfigureAwait(false));
    }

    public Task<Result<PublicPageDto>> GetPageAsync(string spaceKey, string slug, CancellationToken ct) =>
        GetPageAsync(spaceKey, slug, previewToken: null, ct);

    public async Task<Result<PublicPageDto>> GetPageAsync(string spaceKey, string slug, string? previewToken, CancellationToken ct)
    {
        PublicPreviewPayload? preview = null;
        if (!string.IsNullOrWhiteSpace(previewToken))
        {
            var parsed = previewTokens.Validate(previewToken);
            if (!parsed.IsSuccess)
            {
                return Result<PublicPageDto>.Failure(PublicDocumentationErrors.NotFound);
            }

            preview = parsed.Value;
        }

        var loaded = preview is null
            ? await LoadPortalAsync(spaceKey, ct).ConfigureAwait(false)
            : await LoadPortalForPreviewAsync(spaceKey, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<PublicPageDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var (space, portal) = loaded.Value;
        var node = await db.Nodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.SpaceId == space.Id && n.Slug == slug && n.Status == ContentStatus.Current, ct).ConfigureAwait(false);
        if (node is null || node.CurrentVersionId is null)
        {
            return Result<PublicPageDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        if (preview is { } pv)
        {
            if (pv.ContentId != node.Id)
            {
                return Result<PublicPageDto>.Failure(PublicDocumentationErrors.NotFound);
            }

            var settings = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == node.Id, ct).ConfigureAwait(false)
                ?? PagePublicSettings.Create(node.TenantId, node.Id, node.SpaceId);
            try
            {
                return Result<PublicPageDto>.Success(await BuildPageDtoAsync(node, space, portal, settings, ct, isPreview: true).ConfigureAwait(false));
            }
            catch (DomainException ex)
            {
                return Result<PublicPageDto>.Failure(new Error(ex.Code, ex.Message, MapErrorKind(ex.Code)));
            }
        }

        if (!await authorizer.CanReadPageAsync(node.Id, ct).ConfigureAwait(false))
        {
            return Result<PublicPageDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var pubSettings = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == node.Id, ct).ConfigureAwait(false);
        if (pubSettings is null)
        {
            return Result<PublicPageDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var versionId = node.CurrentVersionId!.Value;
        if (await SigningKeyMissingIfNeededAsync(versionId, ct).ConfigureAwait(false) is { } signing)
        {
            return Result<PublicPageDto>.Failure(signing);
        }

        try
        {
            return Result<PublicPageDto>.Success(await cache.GetOrCreateAsync(
                PublicDocumentationCacheKeys.Page(space.Key, slug, versionId, portal.PortalRevision, pubSettings.Revision),
                async token => await BuildPageDtoAsync(node, space, portal, pubSettings, token).ConfigureAwait(false),
                PageTtl,
                ct).ConfigureAwait(false));
        }
        catch (DomainException ex)
        {
            return Result<PublicPageDto>.Failure(new Error(ex.Code, ex.Message, MapErrorKind(ex.Code)));
        }
    }

    private async Task<Error?> SigningKeyMissingIfNeededAsync(Guid versionId, CancellationToken ct)
    {
        var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => v.ContentJson).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (json is null)
        {
            return null;
        }

        var parsed = RaaviDocument.Parse(json);
        return PublicDocumentAttachments.Collect(parsed.Doc).Count > 0 && string.IsNullOrWhiteSpace(options.Value.AttachmentSigningKey)
            ? PublicDocumentationAdminService.SigningKeyMissing
            : null;
    }

    private static ErrorKind MapErrorKind(string code) =>
        code == PublicDocumentationAdminService.SigningKeyMissing.Code ? ErrorKind.Unavailable : ErrorKind.Validation;

    public Task<string> BuildRobotsTxtAsync(string publicDocsApiBase, CancellationToken ct) =>
        Task.FromResult(BuildRobotsTxt(publicDocsApiBase));

    private string BuildRobotsTxt(string publicDocsApiBase)
    {
        if (!options.Value.Enabled)
        {
            return "User-agent: *\nDisallow: /\n";
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("User-agent: *");
        sb.AppendLine("Disallow: /api/");
        foreach (var path in options.Value.RobotsDisallowPaths)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var line = path.Trim();
            if (!line.StartsWith('/'))
            {
                line = "/" + line;
            }

            sb.Append("Disallow: ").AppendLine(line);
        }

        sb.AppendLine("Allow: /docs/");
        sb.Append("Sitemap: ").Append(publicDocsApiBase.TrimEnd('/')).AppendLine("/sitemap.xml");
        return sb.ToString();
    }

    public async Task<Result<string>> BuildSitemapIndexXmlAsync(string publicDocsApiBase, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return Result<string>.Success("<sitemapindex xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"></sitemapindex>");
        }

        var spaces = await (from p in db.SpacePublicPortals.AsNoTracking()
                            join s in db.Spaces.AsNoTracking() on new { p.TenantId, Id = p.Id } equals new { s.TenantId, s.Id }
                            where s.Status == SpaceStatus.Active && (p.Enabled || options.Value.SimplePublicPages)
                            orderby s.Key
                            select new { s.Id, s.Key, p.Enabled, p.UpdatedAt }).ToListAsync(ct).ConfigureAwait(false);

        var apiBase = publicDocsApiBase.TrimEnd('/');
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<sitemapindex xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
        foreach (var space in spaces)
        {
            var ids = await authorizer.GetPublicPageIdsInSpaceAsync(space.Id, ct).ConfigureAwait(false);
            if (ids.Count == 0)
            {
                continue;
            }

            var hasIndexable = await db.PagePublicSettings.AsNoTracking()
                .AnyAsync(p => ids.Contains(p.Id) && p.AllowSearchIndexing, ct).ConfigureAwait(false);
            if (!hasIndexable && !space.Enabled)
            {
                continue;
            }

            sb.Append("  <sitemap><loc>").Append(apiBase).Append("/spaces/").Append(Uri.EscapeDataString(space.Key)).Append("/sitemap.xml</loc>");
            sb.Append("<lastmod>").Append(space.UpdatedAt.UtcDateTime.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append("</lastmod>");
            sb.AppendLine("</sitemap>");
        }

        sb.AppendLine("</sitemapindex>");
        return Result<string>.Success(sb.ToString());
    }

    public async Task<Result<string>> BuildSitemapXmlAsync(string spaceKey, string spaDocsBase, CancellationToken ct)
    {
        var loaded = await LoadPortalAsync(spaceKey, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<string>.Failure(PublicDocumentationErrors.NotFound);
        }

        var (space, portal) = loaded.Value;
        var ids = await authorizer.GetPublicPageIdsInSpaceAsync(space.Id, ct).ConfigureAwait(false);
        var spaBase = $"{spaDocsBase.TrimEnd('/')}/docs/{space.Key}";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
        if (ids.Count == 0)
        {
            sb.AppendLine("</urlset>");
            return Result<string>.Success(sb.ToString());
        }

        if (portal.Enabled)
        {
            AppendSitemapUrl(sb, spaBase, portal.UpdatedAt.UtcDateTime);
        }

        var pages = await (from n in db.Nodes.AsNoTracking()
                           join s in db.PagePublicSettings.AsNoTracking() on n.Id equals s.Id
                           where ids.Contains(n.Id) && s.AllowSearchIndexing
                           select new { n.Slug, n.UpdatedAt }).ToListAsync(ct).ConfigureAwait(false);
        foreach (var p in pages)
        {
            AppendSitemapUrl(sb, $"{spaBase}/{Uri.EscapeDataString(p.Slug)}", p.UpdatedAt.UtcDateTime);
        }

        sb.AppendLine("</urlset>");
        return Result<string>.Success(sb.ToString());
    }

    private static void AppendSitemapUrl(System.Text.StringBuilder sb, string loc, DateTime lastModUtc)
    {
        sb.Append("  <url><loc>").Append(loc).Append("</loc>");
        sb.Append("<lastmod>").Append(lastModUtc.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append("</lastmod>");
        sb.AppendLine("<changefreq>weekly</changefreq><priority>0.5</priority></url>");
    }

    private async Task<PublicPageDto> BuildPageDtoAsync(ContentNode node, Space space, SpacePublicPortal portal, PagePublicSettings settings, CancellationToken ct, bool isPreview = false)
    {
        var versionId = node.CurrentVersionId!.Value;
        var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => v.ContentJson).FirstAsync(ct).ConfigureAwait(false);
        var parsed = RaaviDocument.Parse(json);
        using var doc = JsonDocument.Parse(parsed.Json);
        var body = doc.RootElement.Clone();
        var crumbs = await BuildPublicBreadcrumbsAsync(node.Id, ct).ConfigureAwait(false);
        DateTimeOffset? updatedAt = portal.ShowLastUpdated ? node.PublishedAt ?? node.UpdatedAt : null;
        var meta = new PublicPageMetaDto(settings.MetaDescription, settings.AllowSearchIndexing);
        var now = clock.UtcNow;
        var minted = attachmentTokens.MintForDocument(node.Id, versionId, parsed, now);
        var attachmentTokenMap = minted.ToDictionary(kv => kv.Key.ToString("N"), kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        var plain = parsed.PlainText;
        var suggested = PublicPageSeoHelper.SuggestDescription(plain);
        var siteName = string.IsNullOrWhiteSpace(portal.SeoSiteName)
            ? (string.IsNullOrWhiteSpace(portal.PortalTitle) ? space.Name : portal.PortalTitle!)
            : portal.SeoSiteName!;
        string? attachmentImagePath = null;
        var firstImageId = PublicPageSeoHelper.FindFirstImageAttachmentId(body);
        if (firstImageId is { } imgId && attachmentTokenMap.TryGetValue(imgId.ToString("N"), out var token))
        {
            attachmentImagePath = $"/api/v1/public/docs/attachments/{token}";
        }

        var seo = new PublicPageSeoDto(
            PublicPageSeoHelper.ResolveSeoTitle(node.Title, settings.SeoTitle),
            PublicPageSeoHelper.ResolveDescription(node.Title, settings.MetaDescription, plain),
            string.IsNullOrWhiteSpace(suggested) ? null : suggested,
            PublicPageSeoHelper.DocsCanonicalPath(space.Key, node.Slug),
            settings.CanonicalUrl,
            PublicPageSeoHelper.ResolveOgImageUrl(settings.OgImageUrl, portal.DefaultOgImageUrl, null),
            attachmentImagePath,
            settings.AllowSearchIndexing,
            settings.RobotsNoArchive,
            siteName,
            portal.DefaultLocale,
            updatedAt ?? node.PublishedAt ?? node.UpdatedAt,
            crumbs);
        return new PublicPageDto(node.Title, node.Slug, body, versionId, node.CurrentVersionNumber, updatedAt, crumbs, meta, seo, portal.PortalRevision, settings.Revision, attachmentTokenMap, isPreview);
    }

    private async Task<IReadOnlyList<PublicBreadcrumbDto>> BuildPublicBreadcrumbsAsync(Guid contentId, CancellationToken ct)
    {
        var ancestors = await db.Closure.AsNoTracking()
            .Where(c => c.DescendantId == contentId && c.Depth > 0)
            .OrderByDescending(c => c.Depth)
            .Select(c => c.AncestorId)
            .ToListAsync(ct).ConfigureAwait(false);
        var crumbs = new List<PublicBreadcrumbDto>();
        foreach (var ancestorId in ancestors)
        {
            if (!await authorizer.CanReadPageAsync(ancestorId, ct).ConfigureAwait(false))
            {
                continue;
            }

            var n = await db.Nodes.AsNoTracking().Where(x => x.Id == ancestorId).Select(x => new { x.Title, x.Slug }).FirstAsync(ct).ConfigureAwait(false);
            crumbs.Add(new PublicBreadcrumbDto(n.Title, n.Slug));
        }

        return crumbs;
    }

    private async Task<(Space Space, SpacePublicPortal Portal)?> LoadPortalForPreviewAsync(string spaceKey, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return null;
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Key == spaceKey, ct).ConfigureAwait(false);
        if (space is null || space.Status != SpaceStatus.Active)
        {
            return null;
        }

        var portal = await db.SpacePublicPortals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == space.Id, ct).ConfigureAwait(false);
        portal ??= SpacePublicPortal.Create(space.TenantId, space.Id, Guid.Empty, clock.UtcNow);
        return (space, portal);
    }

    private async Task<(Space Space, SpacePublicPortal Portal)?> LoadPortalAsync(string spaceKey, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return null;
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Key == spaceKey, ct).ConfigureAwait(false);
        if (space is null || space.Status != SpaceStatus.Active)
        {
            return null;
        }

        var portal = await db.SpacePublicPortals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == space.Id, ct).ConfigureAwait(false);
        if (portal is null || !portal.Enabled)
        {
            if (!options.Value.SimplePublicPages)
            {
                return null;
            }

            portal ??= SpacePublicPortal.Create(space.TenantId, space.Id, Guid.Empty, clock.UtcNow);
        }

        return (space, portal);
    }

    private static PublicPortalConfigDto ToPortalDto(Space space, SpacePublicPortal portal)
    {
        var title = string.IsNullOrWhiteSpace(portal.PortalTitle) ? space.Name : portal.PortalTitle!;
        var siteName = string.IsNullOrWhiteSpace(portal.SeoSiteName) ? title : portal.SeoSiteName!;
        return new(
            space.Key,
            title,
            portal.PortalDescription ?? space.Description,
            portal.DefaultLocale,
            siteName,
            portal.DefaultOgImageUrl,
            portal.ShowSearch,
            portal.ShowToc,
            portal.ShowBreadcrumbs,
            portal.ShowLastUpdated,
            portal.PortalRevision,
            portal.HomePageContentId);
    }

    private static List<PublicNavNodeDto> BuildTree(IReadOnlyList<(Guid Id, Guid? ParentId, string Title, string Slug)> nodes, Guid? parentId)
    {
        return nodes.Where(n => n.ParentId == parentId)
            .Select(n => new PublicNavNodeDto(n.Title, n.Slug, BuildTree(nodes, n.Id)))
            .ToList();
    }
}

public static class PublicDocumentationErrors
{
    public static readonly Error NotFound = new("public_docs.not_found", "Not found.", ErrorKind.NotFound);
}
