namespace Raavi.AI.Handoff;

/// <summary>Safe http(s) destinations for external AI websites — no javascript:, data:, or protocol-relative URLs.</summary>
public static class HandoffUrlRules
{
    public static bool IsSafeBaseUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url) || url != url.Trim() || url.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        if (url.Contains("://@", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }
}