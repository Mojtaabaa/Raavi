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
    string? FooterMarkdown);

public sealed record PublicPageMatrixItemDto(
    Guid ContentId,
    string Title,
    string Slug,
    bool WikiPublished,
    bool IsPublic,
    bool AllowSearchIndexing,
    bool ViewRestrictionsBlockPublic,
    string? MetaDescription,
    int SettingsRevision);

public sealed record UpdatePagePublicSettingsRequest(
    bool IsPublic,
    bool AllowSearchIndexing,
    string? MetaDescription);

public sealed record PublicPreviewTokenDto(string Token, DateTimeOffset ExpiresAt);

public sealed record CreatePublicPreviewTokenRequest(Guid ContentId);

public sealed record BulkPublishPagesResult(int Published, int Skipped);

public sealed record PagePublicAccessDto(
    bool IsPublic,
    bool AllowSearchIndexing,
    string? MetaDescription,
    string SpaceKey,
    string Slug,
    string PublicPath,
    bool WikiPublished,
    bool CanManage);
