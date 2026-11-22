using System.Text.Json;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application;

public sealed record PublicSpaceListItemDto(string Key, string Name, string? Description);

public sealed record PublicPortalConfigDto(
    string SpaceKey,
    string Title,
    string? Description,
    string DefaultLocale,
    bool ShowSearch,
    bool ShowToc,
    bool ShowBreadcrumbs,
    bool ShowLastUpdated,
    long PortalRevision,
    Guid? HomePageContentId);

public sealed record PublicNavNodeDto(string Title, string Slug, IReadOnlyList<PublicNavNodeDto> Children);

public sealed record PublicBreadcrumbDto(string Title, string Slug);

public sealed record PublicPageMetaDto(string? Description, bool AllowSearchIndexing);

public sealed record PublicPageDto(
    string Title,
    string Slug,
    JsonElement? Body,
    Guid VersionId,
    int VersionNumber,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<PublicBreadcrumbDto> Breadcrumbs,
    PublicPageMetaDto Meta,
    long PortalRevision,
    int SettingsRevision,
    IReadOnlyDictionary<string, string> AttachmentTokens,
    bool IsPreview);

public sealed record PublicSearchHitDto(string Title, string Slug, string Snippet);

public sealed record PublicSearchResultDto(IReadOnlyList<PublicSearchHitDto> Hits);
