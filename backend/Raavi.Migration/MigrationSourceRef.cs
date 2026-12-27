namespace Raavi.Migration;

/// <summary>Parses migration event <c>SourceRef</c> values such as <c>TECH/12345 Page title</c>.</summary>
internal static class MigrationSourceRef
{
    public static bool TryParsePageRef(string? sourceRef, out string spaceKey, out string pageId, out string? title)
    {
        spaceKey = string.Empty;
        pageId = string.Empty;
        title = null;
        if (string.IsNullOrWhiteSpace(sourceRef))
        {
            return false;
        }

        var idx = sourceRef.IndexOf('/');
        if (idx <= 0 || idx >= sourceRef.Length - 1)
        {
            return false;
        }

        spaceKey = sourceRef[..idx].Trim();
        var rest = sourceRef[(idx + 1)..].Trim();
        var sp = rest.IndexOf(' ');
        if (sp > 0)
        {
            pageId = rest[..sp].Trim();
            title = rest[(sp + 1)..].Trim();
        }
        else
        {
            pageId = rest;
        }

        return pageId.Length > 0 && spaceKey.Length > 0;
    }

    public static string? ConfluenceViewUrl(string sourceUrl, string pageId)
    {
        if (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out var baseUri))
        {
            return null;
        }

        var builder = new UriBuilder(baseUri.GetLeftPart(UriPartial.Authority))
        {
            Path = "/pages/viewpage.action",
            Query = "pageId=" + Uri.EscapeDataString(pageId),
        };
        return builder.Uri.AbsoluteUri;
    }
}