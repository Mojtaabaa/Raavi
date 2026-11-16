using System.Text.RegularExpressions;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Editor;

/// <summary>Builds safe embed iframe URLs for <c>raavi.embed</c> (allowlisted hosts only).</summary>
public static partial class EmbedMedia
{
    private static readonly Regex YoutubeId = YoutubeIdRegex();
    private static readonly Regex VimeoId = VimeoIdRegex();
    private static readonly Regex LatLon = LatLonRegex();

    public static string? BuildEmbedSrc(string provider, string reference)
    {
        var p = (provider ?? string.Empty).Trim().ToLowerInvariant();
        var r = (reference ?? string.Empty).Trim();
        if (r.Length is 0 or > 500)
        {
            return null;
        }

        return p switch
        {
            "youtube" when YoutubeId.IsMatch(r) => $"https://www.youtube-nocookie.com/embed/{r}",
            "vimeo" when VimeoId.IsMatch(r) => $"https://player.vimeo.com/video/{r}",
            "openstreetmap" when LatLon.IsMatch(r) => BuildOsm(r),
            "googlemaps" when r.StartsWith("https://www.google.com/maps/embed", StringComparison.OrdinalIgnoreCase) && r.Length <= 500 => r,
            _ => null,
        };
    }

    public static void Validate(string provider, string reference)
    {
        if (BuildEmbedSrc(provider, reference) is null)
        {
            throw new DomainException("content.embed_invalid", "The embed is not valid or uses a disallowed provider.");
        }
    }

    private static string BuildOsm(string reference)
    {
        var parts = reference.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length < 2 || !double.TryParse(parts[0], out var lat) || !double.TryParse(parts[1], out var lon))
        {
            return string.Empty;
        }

        var delta = parts.Length > 2 && double.TryParse(parts[2], out var d) ? d : 0.05;
        var minLon = lon - delta;
        var maxLon = lon + delta;
        var minLat = lat - delta;
        var maxLat = lat + delta;
        return $"https://www.openstreetmap.org/export/embed.html?bbox={minLon:F5}%2C{minLat:F5}%2C{maxLon:F5}%2C{maxLat:F5}&layer=mapnik&marker={lat:F5}%2C{lon:F5}";
    }

    [GeneratedRegex("^[a-zA-Z0-9_-]{6,15}$", RegexOptions.CultureInvariant)]
    private static partial Regex YoutubeIdRegex();

    [GeneratedRegex("^[0-9]{5,12}$", RegexOptions.CultureInvariant)]
    private static partial Regex VimeoIdRegex();

    [GeneratedRegex(@"^-?\d+(\.\d+)?,-?\d+(\.\d+)?(,-?\d+(\.\d+)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex LatLonRegex();
}