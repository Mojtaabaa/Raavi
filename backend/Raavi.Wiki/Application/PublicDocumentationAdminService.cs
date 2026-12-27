using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Configuration;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed class PublicDocumentationAdminService(
    WikiDbContext db,
    SpaceService spaces,
    WikiAuthorizer authz,
    ContentProviderRegistry providers,
    IPublicReadAuthorizer publicAuth,
    ICurrentUser current,
    IClock clock,
    PublicPreviewTokenService previewTokens,
    IOptions<PublicDocumentationOptions> options)
{
    public static readonly Error CannotPublishUnpublishedWiki = new("public_docs.wiki_not_published", "Publish the wiki page before making it public.", ErrorKind.Validation);
    public static readonly Error HomeMustBePublic = new("public_docs.home_not_public", "The portal home page must be a published public page.", ErrorKind.Validation);
    public static readonly Error RestrictionsBlock = new("public_docs.restrictions_block", "View restrictions block anonymous readers on this page.", ErrorKind.Validation);
    public static readonly Error SigningKeyMissing = new(
        "public_docs.signing_key_missing",
        "Public documentation signing is not configured on this server.",
        ErrorKind.Unavailable);

    public async Task<Result<PublicPortalAdminDto>> GetPortalAsync(string spaceKey, CancellationToken ct)
    {
        var space = await LoadAdministeredAsync(spaceKey, ct).ConfigureAwait(false);
        if (!space.IsSuccess)
        {
            return Result<PublicPortalAdminDto>.Failure(space.Error!);
        }

        var portal = await db.SpacePublicPortals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == space.Value.Space.Id, ct).ConfigureAwait(false);
        return Result<PublicPortalAdminDto>.Success(ToAdminDto(portal, options.Value.Enabled));
    }

    public async Task<Result<PublicPortalAdminDto>> UpdatePortalAsync(string spaceKey, UpdatePublicPortalRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var space = await LoadAdministeredAsync(spaceKey, ct, track: true).ConfigureAwait(false);
        if (!space.IsSuccess)
        {
            return Result<PublicPortalAdminDto>.Failure(space.Error!);
        }

        if (body.HomePageContentId is { } homeId)
        {
            if (!await db.Nodes.AsNoTracking().AnyAsync(n => n.Id == homeId && n.SpaceId == space.Value.Space.Id && n.Status == ContentStatus.Current, ct).ConfigureAwait(false))
            {
                return Result<PublicPortalAdminDto>.Failure(WikiErrors.ContentNotFound);
            }

            if (body.Enabled)
            {
                var homePublic = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == homeId, ct).ConfigureAwait(false);
                if (homePublic is null || !homePublic.IsPublic || await publicAuth.ViewRestrictionsBlockPublicAsync(homeId, ct).ConfigureAwait(false))
                {
                    return Result<PublicPortalAdminDto>.Failure(HomeMustBePublic);
                }
            }
        }

        var now = clock.UtcNow;
        var userId = current.UserId;
        string? portalOgImage;
        try
        {
            portalOgImage = NormalizePortalOgImage(body.DefaultOgImageUrl);
        }
        catch (DomainException ex)
        {
            return Result<PublicPortalAdminDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }

        var portal = await db.SpacePublicPortals.FirstOrDefaultAsync(p => p.Id == space.Value.Space.Id, ct).ConfigureAwait(false);
        if (portal is null)
        {
            portal = SpacePublicPortal.Create(space.Value.Space.TenantId, space.Value.Space.Id, userId, now);
            db.SpacePublicPortals.Add(portal);
        }

        portal.Apply(
            body.Enabled,
            body.PortalTitle,
            body.PortalDescription,
            body.DefaultLocale ?? "fa",
            body.HomePageContentId,
            body.ShowSearch,
            body.ShowToc,
            body.ShowBreadcrumbs,
            body.ShowLastUpdated,
            body.ShowContributors,
            body.FooterMarkdown,
            body.SeoSiteName,
            portalOgImage,
            userId,
            now);

        db.Publish(WikiEventTypes.PublicPortalUpdated, new WikiEvent(space.Value.Space.Id, null, userId, space.Value.Space.Name, null), now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<PublicPortalAdminDto>.Success(ToAdminDto(portal, options.Value.Enabled));
    }

    public async Task<Result<IReadOnlyList<PublicPageMatrixItemDto>>> ListPagesAsync(string spaceKey, CancellationToken ct)
    {
        var space = await LoadAdministeredAsync(spaceKey, ct).ConfigureAwait(false);
        if (!space.IsSuccess)
        {
            return Result<IReadOnlyList<PublicPageMatrixItemDto>>.Failure(space.Error!);
        }

        var nodes = await db.Nodes.AsNoTracking()
            .Where(n => n.SpaceId == space.Value.Space.Id && n.ContentType == PageContentProvider.Type && n.Status == ContentStatus.Current)
            .OrderBy(n => n.Title)
            .Select(n => new { n.Id, n.Title, n.Slug, n.CurrentVersionId })
            .ToListAsync(ct).ConfigureAwait(false);
        var ids = nodes.Select(n => n.Id).ToList();
        var settings = await db.PagePublicSettings.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct).ConfigureAwait(false);
        var rows = new List<PublicPageMatrixItemDto>(nodes.Count);
        foreach (var n in nodes)
        {
            settings.TryGetValue(n.Id, out var s);
            var blocked = await publicAuth.ViewRestrictionsBlockPublicAsync(n.Id, ct).ConfigureAwait(false);
            rows.Add(new PublicPageMatrixItemDto(
                n.Id,
                n.Title,
                n.Slug,
                n.CurrentVersionId != null,
                s?.IsPublic ?? false,
                s?.AllowSearchIndexing ?? true,
                blocked,
                s?.MetaDescription,
                s?.SeoTitle,
                s?.RobotsNoArchive ?? false,
                s?.Revision ?? 0));
        }

        return Result<IReadOnlyList<PublicPageMatrixItemDto>>.Success(rows);
    }

    public async Task<Result<PageSeoDto>> GetPageSeoAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await LoadPageForSeoAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<PageSeoDto>.Failure(loaded.Error!);
        }

        var (node, space, canEdit) = loaded.Value;
        var row = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == contentId, ct).ConfigureAwait(false);
        string? suggested = null;
        JsonElement? bodyEl = null;
        if (node.CurrentVersionId is { } versionId)
        {
            var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => v.ContentJson).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (json is not null)
            {
                var parsed = RaaviDocument.Parse(json);
                suggested = PublicPageSeoHelper.SuggestDescription(parsed.PlainText);
                using var doc = JsonDocument.Parse(parsed.Json);
                bodyEl = doc.RootElement.Clone();
            }
        }

        var lengths = PublicPageSeoHelper.MeasureDisplayLengths(
            row?.SeoTitle,
            node.Title,
            row?.MetaDescription,
            suggested);
        var missingAlt = bodyEl is { } b ? PublicPageSeoHelper.CountImagesMissingAlt(b) : 0;

        return Result<PageSeoDto>.Success(new PageSeoDto(
            row?.SeoTitle,
            row?.MetaDescription,
            row?.CanonicalUrl,
            row?.OgImageUrl,
            row?.RobotsNoArchive ?? false,
            row?.AllowSearchIndexing ?? true,
            row?.IsPublic ?? false,
            string.IsNullOrWhiteSpace(suggested) ? null : suggested,
            PublicPageSeoHelper.DocsCanonicalPath(space.Space.Key, node.Slug),
            canEdit,
            lengths.TitleLength,
            lengths.TitleLong,
            lengths.DescriptionLength,
            lengths.DescriptionShort,
            lengths.DescriptionLong,
            missingAlt));
    }

    public async Task<Result<PageSeoDto>> UpdatePageSeoAsync(Guid contentId, UpdatePageSeoRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await LoadPageForSeoAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<PageSeoDto>.Failure(loaded.Error!);
        }

        var (node, spaceRights, canEdit) = loaded.Value;
        if (!canEdit)
        {
            return Result<PageSeoDto>.Failure(WikiErrors.Forbidden);
        }

        var normalized = BuildSeoValues(new UpdatePagePublicSettingsRequest(
            false,
            await ExistingAllowIndexingAsync(contentId, ct).ConfigureAwait(false),
            body.MetaDescription,
            body.SeoTitle,
            body.CanonicalUrl,
            body.OgImageUrl,
            body.RobotsNoArchive));
        if (!normalized.IsSuccess)
        {
            return Result<PageSeoDto>.Failure(normalized.Error!);
        }

        var row = await db.PagePublicSettings.FirstOrDefaultAsync(p => p.Id == contentId, ct).ConfigureAwait(false);
        if (row is null)
        {
            row = PagePublicSettings.Create(spaceRights.Space.TenantId, contentId, node.SpaceId);
            db.PagePublicSettings.Add(row);
        }

        row.ApplySeo(normalized.Value, bumpRevisionWhenPublic: true);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await GetPageSeoAsync(contentId, ct).ConfigureAwait(false);
    }

    private async Task<bool> ExistingAllowIndexingAsync(Guid contentId, CancellationToken ct)
    {
        var row = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == contentId, ct).ConfigureAwait(false);
        return row?.AllowSearchIndexing ?? true;
    }

    private async Task<Result<(ContentNode Node, SpaceRights Space, bool CanEdit)>> LoadPageForSeoAsync(Guid contentId, CancellationToken ct)
    {
        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == contentId && n.ContentType == PageContentProvider.Type, ct).ConfigureAwait(false);
        if (node is null || node.Status == ContentStatus.Trashed)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.ContentNotFound);
        }

        var spaceKey = await db.Spaces.AsNoTracking().Where(s => s.Id == node.SpaceId).Select(s => s.Key).FirstAsync(ct).ConfigureAwait(false);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.ContentNotFound);
        }

        var provider = providers.Get(node.ContentType);
        var rights = await authz.GetContentRightsAsync(node, space, provider, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.ContentNotFound);
        }

        return Result<(ContentNode, SpaceRights, bool)>.Success((node, space, rights.CanEdit));
    }

    public async Task<Result<PagePublicAccessDto>> GetPagePublicAccessAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await LoadPageForPublicSettingsAsync(contentId, requireManage: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<PagePublicAccessDto>.Failure(loaded.Error!);
        }

        var (node, space, canManage) = loaded.Value;
        var row = await db.PagePublicSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == contentId, ct).ConfigureAwait(false);
        string? suggested = null;
        if (node.CurrentVersionId is { } versionId)
        {
            var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => v.ContentJson).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (json is not null)
            {
                suggested = PublicPageSeoHelper.SuggestDescription(RaaviDocument.Parse(json).PlainText);
            }
        }

        return Result<PagePublicAccessDto>.Success(new PagePublicAccessDto(
            row?.IsPublic ?? false,
            row?.AllowSearchIndexing ?? true,
            row?.MetaDescription,
            row?.SeoTitle,
            row?.CanonicalUrl,
            row?.OgImageUrl,
            row?.RobotsNoArchive ?? false,
            string.IsNullOrWhiteSpace(suggested) ? null : suggested,
            PublicPageSeoHelper.DocsCanonicalPath(space.Space.Key, node.Slug),
            space.Space.Key,
            node.Slug,
            PublicPagePaths.ShortPath(space.Space.Key, node.Slug),
            node.CurrentVersionId != null,
            canManage));
    }

    public async Task<Result<PublicPageMatrixItemDto>> UpdatePageSettingsAsync(Guid contentId, UpdatePagePublicSettingsRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await LoadPageForPublicSettingsAsync(contentId, requireManage: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<PublicPageMatrixItemDto>.Failure(loaded.Error!);
        }

        var (node, spaceRights, _) = loaded.Value;
        var nodeTracked = await db.Nodes.FirstOrDefaultAsync(n => n.Id == contentId, ct).ConfigureAwait(false);
        if (nodeTracked is null || nodeTracked.Status != ContentStatus.Current)
        {
            return Result<PublicPageMatrixItemDto>.Failure(WikiErrors.ContentNotFound);
        }

        var now = clock.UtcNow;
        var userId = current.UserId;
        var seoResult = BuildSeoValues(body);
        if (!seoResult.IsSuccess)
        {
            return Result<PublicPageMatrixItemDto>.Failure(seoResult.Error!);
        }

        if (body.IsPublic)
        {
            if (node.CurrentVersionId is null)
            {
                return Result<PublicPageMatrixItemDto>.Failure(CannotPublishUnpublishedWiki);
            }

            if (!options.Value.SimplePublicPages)
            {
                if (await publicAuth.ViewRestrictionsBlockPublicAsync(contentId, ct).ConfigureAwait(false))
                {
                    return Result<PublicPageMatrixItemDto>.Failure(RestrictionsBlock);
                }

                await EnsurePortalEnabledForPublicPageAsync(spaceRights.Space, userId, now, ct).ConfigureAwait(false);
            }
        }

        var row = await db.PagePublicSettings.FirstOrDefaultAsync(p => p.Id == contentId, ct).ConfigureAwait(false);
        if (row is null)
        {
            row = PagePublicSettings.Create(spaceRights.Space.TenantId, contentId, nodeTracked.SpaceId);
            db.PagePublicSettings.Add(row);
        }

        var wasPublic = row.IsPublic;
        if (body.IsPublic)
        {
            row.Publish(userId, now, seoResult.Value);
        }
        else
        {
            if (row.IsPublic)
            {
                row.Unpublish(userId, now);
            }

            row.ApplySeo(seoResult.Value, bumpRevisionWhenPublic: false);
        }

        db.Publish(
            body.IsPublic ? WikiEventTypes.PublicPagePublished : WikiEventTypes.PublicPageUnpublished,
            new WikiEvent(nodeTracked.SpaceId, contentId, userId, nodeTracked.Title, nodeTracked.CurrentVersionNumber),
            now);

        var portal = await db.SpacePublicPortals.FirstOrDefaultAsync(p => p.Id == nodeTracked.SpaceId, ct).ConfigureAwait(false);
        if (portal is not null && portal.HomePageContentId == contentId && !body.IsPublic && wasPublic)
        {
            portal.Apply(
                portal.Enabled,
                portal.PortalTitle,
                portal.PortalDescription,
                portal.DefaultLocale,
                homePageContentId: null,
                portal.ShowSearch,
                portal.ShowToc,
                portal.ShowBreadcrumbs,
                portal.ShowLastUpdated,
                portal.ShowContributors,
                portal.FooterMarkdown,
                portal.SeoSiteName,
                portal.DefaultOgImageUrl,
                userId,
                now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var blocked = await publicAuth.ViewRestrictionsBlockPublicAsync(contentId, ct).ConfigureAwait(false);
        return Result<PublicPageMatrixItemDto>.Success(new PublicPageMatrixItemDto(
            contentId,
            nodeTracked.Title,
            nodeTracked.Slug,
            nodeTracked.CurrentVersionId != null,
            row.IsPublic,
            row.AllowSearchIndexing,
            blocked,
            row.MetaDescription,
            row.SeoTitle,
            row.RobotsNoArchive,
            row.Revision));
    }

    public async Task<Result<PublicPreviewTokenDto>> CreatePreviewTokenAsync(string spaceKey, CreatePublicPreviewTokenRequest body, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return Result<PublicPreviewTokenDto>.Failure(new Error("public_docs.disabled", "Public documentation is disabled for this installation.", ErrorKind.Validation));
        }

        if (string.IsNullOrWhiteSpace(options.Value.AttachmentSigningKey))
        {
            return Result<PublicPreviewTokenDto>.Failure(SigningKeyMissing);
        }

        var space = await LoadAdministeredAsync(spaceKey, ct).ConfigureAwait(false);
        if (!space.IsSuccess)
        {
            return Result<PublicPreviewTokenDto>.Failure(space.Error!);
        }

        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == body.ContentId && n.SpaceId == space.Value.Space.Id && n.Status == ContentStatus.Current, ct).ConfigureAwait(false);
        if (node is null || node.CurrentVersionId is null)
        {
            return Result<PublicPreviewTokenDto>.Failure(WikiErrors.ContentNotFound);
        }

        var now = clock.UtcNow;
        var payload = previewTokens.MintFor(body.ContentId, current.UserId, now);
        try
        {
            return Result<PublicPreviewTokenDto>.Success(new PublicPreviewTokenDto(previewTokens.Mint(payload), payload.ExpiresAt));
        }
        catch (InvalidOperationException)
        {
            return Result<PublicPreviewTokenDto>.Failure(SigningKeyMissing);
        }
    }

    public async Task<Result<BulkPublishPagesResult>> BulkPublishSpaceAsync(string spaceKey, CancellationToken ct)
    {
        var space = await LoadAdministeredAsync(spaceKey, ct, track: true).ConfigureAwait(false);
        if (!space.IsSuccess)
        {
            return Result<BulkPublishPagesResult>.Failure(space.Error!);
        }

        var nodes = await db.Nodes.AsNoTracking()
            .Where(n => n.SpaceId == space.Value.Space.Id && n.Status == ContentStatus.Current
                        && n.ContentType == PageContentProvider.Type && n.CurrentVersionId != null)
            .Select(n => new { n.Id, n.Title, n.Slug, n.CurrentVersionNumber })
            .ToListAsync(ct).ConfigureAwait(false);

        if (nodes.Count == 0)
        {
            return Result<BulkPublishPagesResult>.Success(new BulkPublishPagesResult(0, 0));
        }

        var existingSettings = await db.PagePublicSettings
            .Where(p => p.SpaceId == space.Value.Space.Id)
            .ToDictionaryAsync(p => p.Id, ct).ConfigureAwait(false);

        var now = clock.UtcNow;
        var userId = current.UserId;
        var published = 0;
        var skipped = 0;

        if (!options.Value.SimplePublicPages)
        {
            await EnsurePortalEnabledForPublicPageAsync(space.Value.Space, userId, now, ct).ConfigureAwait(false);
        }

        foreach (var node in nodes)
        {
            if (!options.Value.SimplePublicPages && await publicAuth.ViewRestrictionsBlockPublicAsync(node.Id, ct).ConfigureAwait(false))
            {
                skipped++;
                continue;
            }

            if (!existingSettings.TryGetValue(node.Id, out var row))
            {
                row = PagePublicSettings.Create(space.Value.Space.TenantId, node.Id, space.Value.Space.Id);
                db.PagePublicSettings.Add(row);
                existingSettings[node.Id] = row;
            }

            if (!row.IsPublic)
            {
                row.Publish(userId, now, ToSeoValues(row));
                db.Publish(WikiEventTypes.PublicPagePublished,
                    new WikiEvent(space.Value.Space.Id, node.Id, userId, node.Title, node.CurrentVersionNumber), now);
                published++;
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<BulkPublishPagesResult>.Success(new BulkPublishPagesResult(published, skipped));
    }

    private async Task EnsurePortalEnabledForPublicPageAsync(Space space, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        var portal = await db.SpacePublicPortals.FirstOrDefaultAsync(p => p.Id == space.Id, ct).ConfigureAwait(false);
        if (portal is null)
        {
            portal = SpacePublicPortal.Create(space.TenantId, space.Id, userId, now);
            portal.Apply(true, null, null, "fa", null, true, true, true, true, false, null, null, null, userId, now);
            db.SpacePublicPortals.Add(portal);
            return;
        }

        if (!portal.Enabled)
        {
            portal.Apply(
                true,
                portal.PortalTitle,
                portal.PortalDescription,
                portal.DefaultLocale,
                portal.HomePageContentId,
                portal.ShowSearch,
                portal.ShowToc,
                portal.ShowBreadcrumbs,
                portal.ShowLastUpdated,
                portal.ShowContributors,
                portal.FooterMarkdown,
                portal.SeoSiteName,
                portal.DefaultOgImageUrl,
                userId,
                now);
        }
    }

    private static PagePublicSeoValues ToSeoValues(PagePublicSettings row) => new(
        row.AllowSearchIndexing,
        row.MetaDescription,
        row.SeoTitle,
        row.CanonicalUrl,
        row.OgImageUrl,
        row.RobotsNoArchive);

    private static Result<PagePublicSeoValues> BuildSeoValues(UpdatePagePublicSettingsRequest body)
    {
        try
        {
            var canonical = string.IsNullOrWhiteSpace(body.CanonicalUrl)
                ? null
                : PublicPageSeoHelper.NormalizeOptionalUrl(body.CanonicalUrl, PagePublicSettings.MaxCanonicalUrlLength);
            var og = string.IsNullOrWhiteSpace(body.OgImageUrl)
                ? null
                : PublicPageSeoHelper.NormalizeOptionalUrl(body.OgImageUrl, PagePublicSettings.MaxOgImageUrlLength);
            return Result<PagePublicSeoValues>.Success(new PagePublicSeoValues(
                body.AllowSearchIndexing,
                body.MetaDescription,
                body.SeoTitle,
                canonical,
                og,
                body.RobotsNoArchive));
        }
        catch (DomainException ex)
        {
            return Result<PagePublicSeoValues>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }

    private static string? NormalizePortalOgImage(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        return PublicPageSeoHelper.NormalizeOptionalUrl(url, SpacePublicPortal.MaxDefaultOgImageUrlLength);
    }

    private async Task<Result<(ContentNode Node, SpaceRights Space, bool CanManage)>> LoadPageForPublicSettingsAsync(
        Guid contentId,
        bool requireManage,
        CancellationToken ct)
    {
        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == contentId && n.ContentType == PageContentProvider.Type, ct).ConfigureAwait(false);
        if (node is null || node.Status == ContentStatus.Trashed)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.ContentNotFound);
        }

        var spaceKey = await db.Spaces.AsNoTracking().Where(s => s.Id == node.SpaceId).Select(s => s.Key).FirstAsync(ct).ConfigureAwait(false);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.ContentNotFound);
        }

        var provider = providers.Get(node.ContentType);
        var rights = await authz.GetContentRightsAsync(node, space, provider, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.ContentNotFound);
        }

        var canManage = rights.CanRestrict || space.CanAdminister;
        if (requireManage && !canManage)
        {
            return Result<(ContentNode, SpaceRights, bool)>.Failure(WikiErrors.Forbidden);
        }

        return Result<(ContentNode, SpaceRights, bool)>.Success((node, space, canManage));
    }

    private async Task<Result<SpaceRights>> LoadAdministeredAsync(string spaceKey, CancellationToken ct, bool track = false)
    {
        var loaded = await spaces.LoadAsync(spaceKey, requireView: false, ct, track).ConfigureAwait(false);
        if (loaded is null || !(loaded.CanView || loaded.CanAdminister))
        {
            return Result<SpaceRights>.Failure(WikiErrors.SpaceNotFound);
        }

        return loaded.CanAdminister ? Result<SpaceRights>.Success(loaded) : Result<SpaceRights>.Failure(WikiErrors.Forbidden);
    }

    private static PublicPortalAdminDto ToAdminDto(SpacePublicPortal? portal, bool tenantEnabled) => portal is null
        ? new PublicPortalAdminDto(tenantEnabled, false, null, null, "fa", null, true, true, true, true, false, null, null, null, 0, DateTimeOffset.MinValue)
        : new PublicPortalAdminDto(
            tenantEnabled,
            portal.Enabled,
            portal.PortalTitle,
            portal.PortalDescription,
            portal.DefaultLocale,
            portal.HomePageContentId,
            portal.ShowSearch,
            portal.ShowToc,
            portal.ShowBreadcrumbs,
            portal.ShowLastUpdated,
            portal.ShowContributors,
            portal.FooterMarkdown,
            portal.SeoSiteName,
            portal.DefaultOgImageUrl,
            portal.PortalRevision,
            portal.UpdatedAt);
}
