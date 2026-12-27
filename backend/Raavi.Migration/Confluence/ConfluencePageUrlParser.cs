namespace Raavi.Migration.Confluence;

/// <summary>Parses Confluence Server/Data Center page URLs into REST lookup parameters.</summary>
public static class ConfluencePageUrlParser
{
    public sealed record Parsed(Uri BaseUrl, string? ContentId, string? SpaceKey, string? Title);

    public static Parsed Parse(string pageUrl)
    {
        if (!Uri.TryCreate(pageUrl?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new ConfluenceSourceException("confluence.url_invalid", "The Confluence page address must be a full http(s) URL.");
        }

        var baseUrl = new Uri(uri.GetLeftPart(UriPartial.Authority).TrimEnd('/') + "/");
        var path = uri.AbsolutePath.TrimEnd('/');
        if (TryQuery(uri, "pageId", out var pageId) && pageId.All(char.IsDigit))
        {
            return new Parsed(baseUrl, pageId, null, null);
        }

        if (path.Contains("/pages/viewpage.action", StringComparison.OrdinalIgnoreCase) && TryQuery(uri, "pageId", out var id2) && id2.All(char.IsDigit))
        {
            return new Parsed(baseUrl, id2, null, null);
        }

        const string display = "/display/";
        var di = path.IndexOf(display, StringComparison.OrdinalIgnoreCase);
        if (di >= 0)
        {
            var rest = path[(di + display.Length)..];
            var slash = rest.IndexOf('/');
            if (slash < 0)
            {
                var keyOnly = Uri.UnescapeDataString(rest.Replace('+', ' '));
                return new Parsed(baseUrl, null, keyOnly, null);
            }

            var spaceKey = Uri.UnescapeDataString(rest[..slash]);
            var title = Uri.UnescapeDataString(rest[(slash + 1)..].Replace('+', ' '));
            return new Parsed(baseUrl, null, spaceKey, title);
        }

        throw new ConfluenceSourceException("confluence.url_unrecognized", "Use a viewpage link (with pageId) or a /display/SPACE/Title URL.");
    }

    public static string ViewPageUrl(Uri baseUrl, string contentId) =>
        $"{baseUrl.AbsoluteUri.TrimEnd('/')}/pages/viewpage.action?pageId={Uri.EscapeDataString(contentId)}";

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
}