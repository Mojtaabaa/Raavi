namespace Raavi.Wiki.Application;

internal static class QuickCaptureSupport
{
    public static readonly HashSet<string> UrlKinds = new(StringComparer.OrdinalIgnoreCase) { "link", "web" };

    public static readonly HashSet<string> KnownKinds = new(StringComparer.OrdinalIgnoreCase) { "note", "link", "task", "web" };

    public static string NormalizeKind(string? kind) =>
        KnownKinds.Contains(kind ?? "") ? kind!.ToLowerInvariant() : "note";

    public static bool IsUrlKind(string kind) => UrlKinds.Contains(kind);

    public static string? NormalizeCaptureUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return trimmed.ToLowerInvariant();
        }

        var builder = new UriBuilder(uri) { Fragment = "" };
        var s = builder.Uri.ToString();
        if (s.EndsWith('/') && builder.Path is not "/" and not "")
        {
            s = s[..^1];
        }

        return s.ToLowerInvariant();
    }
}