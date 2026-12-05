using System.Text.RegularExpressions;

namespace Raavi.Application.Integrations;

/// <summary>Extracts Confluence content ids from wiki URLs (shared with migration and connectors).</summary>
public static class ConfluencePageIdParser
{
    public static string? FromUrl(string? url, string? globalId)
    {
        if (!string.IsNullOrWhiteSpace(globalId))
        {
            var m = Regex.Match(globalId, @"(?:^|[&?])pageId=(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Success)
            {
                return m.Groups[1].Value;
            }
        }

        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var q = GetQueryValue(uri.Query, "pageId");
        if (!string.IsNullOrWhiteSpace(q) && q.All(char.IsDigit))
        {
            return q;
        }

        var path = Regex.Match(
            uri.AbsolutePath,
            @"/(?:wiki/)?spaces/[^/]+/pages/(\d+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return path.Success ? path.Groups[1].Value : null;
    }

    public static bool UrlMatchesConfluenceHost(string? url, Uri confluenceBase)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return string.Equals(uri.Host, confluenceBase.Host, StringComparison.OrdinalIgnoreCase)
            && uri.Port == confluenceBase.Port;
    }

    private static string? GetQueryValue(string query, string key)
    {
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = part.IndexOf('=');
            if (idx <= 0)
            {
                continue;
            }

            if (!string.Equals(Uri.UnescapeDataString(part[..idx]), key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return Uri.UnescapeDataString(part[(idx + 1)..]);
        }

        return null;
    }
}