namespace Raavi.Wiki.Application;

public sealed record PublicPortalAdminDto(
    bool TenantFeatureEnabled,
    bool Enabled,
    string? PortalTitle,
    string? PortalDescription,
    string DefaultLocale,
    Guid? HomePageContentId,
    bool ShowSearch,
    bool ShowToc,
    bool ShowBreadcrumbs,
    bool ShowLastUpdated,
    bool ShowContributors,
    string? FooterMarkdown,
    string? SeoSiteName,
    string? DefaultOgImageUrl,
    long PortalRevision,
    DateTimeOffset UpdatedAt);

public sealed record UpdatePublicPortalRequest(
    bool Enabled,
    string? PortalTitle,
    string? PortalDescription,
    string? DefaultLocale,
    Guid? HomePageContentId,
    bool ShowSearch,
    bool ShowToc,
    bool ShowBreadcrumbs,
    bool ShowLastUpdated,
    bool ShowContributors,
    string? FooterMarkdown,
    string? SeoSiteName,
    string? DefaultOgImageUrl);

public sealed record PublicPageMatrixItemDto(
    Guid ContentId,
    string Title,
    string Slug,
    bool WikiPublished,
    bool IsPublic,
    bool AllowSearchIndexing,
    bool ViewRestrictionsBlockPublic,
    string? MetaDescription,
    string? SeoTitle,
    bool RobotsNoArchive,
    int SettingsRevision);

public sealed record UpdatePagePublicSettingsRequest(
    bool IsPublic,
    bool AllowSearchIndexing,
    string? MetaDescription,
    string? SeoTitle,
    string? CanonicalUrl,
    string? OgImageUrl,
    bool RobotsNoArchive);

public sealed record PublicPreviewTokenDto(string Token, DateTimeOffset ExpiresAt);

public sealed record CreatePublicPreviewTokenRequest(Guid ContentId);

public sealed record BulkPublishPagesResult(int Published, int Skipped);

public sealed record PageSeoDto(
    string? SeoTitle,
    string? MetaDescription,
    string? CanonicalUrl,
    string? OgImageUrl,
    bool RobotsNoArchive,
    bool AllowSearchIndexing,
    bool IsPublic,
    string? SuggestedMetaDescription,
    string DefaultCanonicalPath,
    bool CanEdit,
    int TitleLength,
    bool TitleLong,
    int DescriptionLength,
    bool DescriptionShort,
    bool DescriptionLong,
    int ImagesMissingAlt);

public sealed record UpdatePageSeoRequest(
    string? SeoTitle,
    string? MetaDescription,
    string? CanonicalUrl,
    string? OgImageUrl,
    bool RobotsNoArchive);

public sealed record PagePublicAccessDto(
    bool IsPublic,
    bool AllowSearchIndexing,
    string? MetaDescription,
    string? SeoTitle,
    string? CanonicalUrl,
    string? OgImageUrl,
    bool RobotsNoArchive,
    string? SuggestedMetaDescription,
    string DefaultCanonicalPath,
    string SpaceKey,
    string Slug,
    string PublicPath,
    bool WikiPublished,
    bool CanManage);
