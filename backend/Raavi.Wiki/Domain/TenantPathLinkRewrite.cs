using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-tenant mapping of path-prefix hrefs (e.g. <c>vianna/…</c>) to an absolute base URL.</summary>
public sealed class TenantPathLinkRewrite : Entity, ITenantOwned
{
    public const int MaxPrefixLength = 200;
    public const int MaxBaseUrlLength = 500;

    private TenantPathLinkRewrite() { }

    public Guid TenantId { get; private set; }

    public string Prefix { get; private set; } = string.Empty;

    public string BaseUrl { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public static TenantPathLinkRewrite Create(string prefix, string baseUrl, int sortOrder) =>
        new()
        {
            Prefix = NormalizePrefix(prefix),
            BaseUrl = NormalizeBaseUrl(baseUrl),
            SortOrder = sortOrder,
        };

    public void Update(string prefix, string baseUrl, int sortOrder)
    {
        Prefix = NormalizePrefix(prefix);
        BaseUrl = NormalizeBaseUrl(baseUrl);
        SortOrder = sortOrder;
    }

    private static string NormalizePrefix(string prefix)
    {
        var p = (prefix ?? string.Empty).Trim().Trim('/').ToLowerInvariant();
        if (p.Length is 0 or > MaxPrefixLength || p.Contains('\\', StringComparison.Ordinal))
        {
            throw new DomainException("link_rewrite.prefix_invalid", "Prefix is required (host or path segment; max 200 characters).");
        }

        foreach (var ch in p)
        {
            if (char.IsLetterOrDigit(ch) || ch is '.' or '-' or '/' or ':')
            {
                continue;
            }

            throw new DomainException("link_rewrite.prefix_invalid", "Prefix is required (host or path segment; max 200 characters).");
        }

        return p;
    }

    private static string NormalizeBaseUrl(string baseUrl)
    {
        var u = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || u.Length > MaxBaseUrlLength)
        {
            throw new DomainException("link_rewrite.base_invalid", "Base URL must be an absolute http(s) URL.");
        }

        return u;
    }
}