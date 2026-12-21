using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-space public documentation portal shell (ADR-058). Enabling does not publish pages.</summary>
public sealed class SpacePublicPortal : Entity, ITenantOwned
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 1000;
    public const int MaxFooterLength = 2000;
    public const int MaxLocaleLength = 8;
    public const int MaxSeoSiteNameLength = 200;
    public const int MaxDefaultOgImageUrlLength = 500;

    private SpacePublicPortal() { }

    public Guid TenantId { get; private set; }

    public bool Enabled { get; private set; }

    public string? PortalTitle { get; private set; }

    public string? PortalDescription { get; private set; }

    public string DefaultLocale { get; private set; } = "fa";

    public Guid? HomePageContentId { get; private set; }

    public bool ShowSearch { get; private set; } = true;

    public bool ShowToc { get; private set; } = true;

    public bool ShowBreadcrumbs { get; private set; } = true;

    public bool ShowLastUpdated { get; private set; } = true;

    public bool ShowContributors { get; private set; }

    public string? FooterMarkdown { get; private set; }

    public string? SeoSiteName { get; private set; }

    public string? DefaultOgImageUrl { get; private set; }

    public long PortalRevision { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static SpacePublicPortal Create(Guid tenantId, Guid spaceId, Guid userId, DateTimeOffset now) => new()
    {
        TenantId = tenantId,
        Id = spaceId, // 1:1 with Space
        UpdatedBy = userId,
        UpdatedAt = now,
    };

    public void Apply(
        bool enabled,
        string? portalTitle,
        string? portalDescription,
        string defaultLocale,
        Guid? homePageContentId,
        bool showSearch,
        bool showToc,
        bool showBreadcrumbs,
        bool showLastUpdated,
        bool showContributors,
        string? footerMarkdown,
        string? seoSiteName,
        string? defaultOgImageUrl,
        Guid userId,
        DateTimeOffset now)
    {
        Enabled = enabled;
        PortalTitle = string.IsNullOrWhiteSpace(portalTitle) ? null : portalTitle.Trim();
        PortalDescription = string.IsNullOrWhiteSpace(portalDescription) ? null : portalDescription.Trim();
        DefaultLocale = string.IsNullOrWhiteSpace(defaultLocale) ? "fa" : defaultLocale.Trim();
        HomePageContentId = homePageContentId;
        ShowSearch = showSearch;
        ShowToc = showToc;
        ShowBreadcrumbs = showBreadcrumbs;
        ShowLastUpdated = showLastUpdated;
        ShowContributors = showContributors;
        FooterMarkdown = string.IsNullOrWhiteSpace(footerMarkdown) ? null : footerMarkdown.Trim();
        SeoSiteName = TruncateOptional(seoSiteName, MaxSeoSiteNameLength);
        DefaultOgImageUrl = TruncateOptional(defaultOgImageUrl, MaxDefaultOgImageUrlLength);
        Touch(userId, now);
    }

    private static string? TruncateOptional(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    public void Touch(Guid userId, DateTimeOffset now)
    {
        UpdatedBy = userId;
        UpdatedAt = now;
        PortalRevision++;
    }
}

public sealed record PagePublicSeoValues(
    bool AllowSearchIndexing,
    string? MetaDescription,
    string? SeoTitle,
    string? CanonicalUrl,
    string? OgImageUrl,
    bool RobotsNoArchive);

/// <summary>Explicit anonymous publication for one wiki page.</summary>
public sealed class PagePublicSettings : Entity, ITenantOwned
{
    public const int MaxMetaDescriptionLength = 500;
    public const int MaxSeoTitleLength = 200;
    public const int MaxCanonicalUrlLength = 500;
    public const int MaxOgImageUrlLength = 500;

    private PagePublicSettings() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public bool IsPublic { get; private set; }

    public bool AllowSearchIndexing { get; private set; } = true;

    public string? MetaDescription { get; private set; }

    public string? SeoTitle { get; private set; }

    public string? CanonicalUrl { get; private set; }

    public string? OgImageUrl { get; private set; }

    public bool RobotsNoArchive { get; private set; }

    public DateTimeOffset? PublicPublishedAt { get; private set; }

    public Guid? PublicPublishedBy { get; private set; }

    public DateTimeOffset? PublicUnpublishedAt { get; private set; }

    public int Revision { get; private set; } = 1;

    public static PagePublicSettings Create(Guid tenantId, Guid contentId, Guid spaceId) => new()
    {
        TenantId = tenantId,
        Id = contentId,
        SpaceId = spaceId,
    };

    public void Publish(Guid userId, DateTimeOffset now, PagePublicSeoValues seo)
    {
        ArgumentNullException.ThrowIfNull(seo);
        IsPublic = true;
        ApplySeo(seo);
        PublicPublishedAt = now;
        PublicPublishedBy = userId;
        PublicUnpublishedAt = null;
        Revision++;
    }

    public void ApplySeo(PagePublicSeoValues seo, bool bumpRevisionWhenPublic = true)
    {
        ArgumentNullException.ThrowIfNull(seo);
        var changed = seo.AllowSearchIndexing != AllowSearchIndexing
            || !string.Equals(NormalizeStored(MetaDescription), NormalizeStored(seo.MetaDescription), StringComparison.Ordinal)
            || !string.Equals(NormalizeStored(SeoTitle), NormalizeStored(seo.SeoTitle), StringComparison.Ordinal)
            || !string.Equals(NormalizeStored(CanonicalUrl), NormalizeStored(seo.CanonicalUrl), StringComparison.Ordinal)
            || !string.Equals(NormalizeStored(OgImageUrl), NormalizeStored(seo.OgImageUrl), StringComparison.Ordinal)
            || seo.RobotsNoArchive != RobotsNoArchive;

        AllowSearchIndexing = seo.AllowSearchIndexing;
        MetaDescription = TruncateOptional(seo.MetaDescription, MaxMetaDescriptionLength);
        SeoTitle = TruncateOptional(seo.SeoTitle, MaxSeoTitleLength);
        CanonicalUrl = TruncateOptional(seo.CanonicalUrl, MaxCanonicalUrlLength);
        OgImageUrl = TruncateOptional(seo.OgImageUrl, MaxOgImageUrlLength);
        RobotsNoArchive = seo.RobotsNoArchive;

        if (changed && IsPublic && bumpRevisionWhenPublic)
        {
            Revision++;
        }
    }

    private static string? NormalizeStored(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? TruncateOptional(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    public void Unpublish(Guid userId, DateTimeOffset now)
    {
        if (!IsPublic)
        {
            return;
        }

        IsPublic = false;
        PublicUnpublishedAt = now;
        Revision++;
        _ = userId;
    }
}
