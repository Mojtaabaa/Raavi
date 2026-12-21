using System.Text;
using System.Text.Json;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Application;

public static class PublicPageSeoHelper
{
    public const int SuggestedDescriptionLength = 160;
    public const int RecommendedTitleDisplayLength = 60;
    public const int RecommendedDescriptionDisplayLength = 160;

    public static string? NormalizeOptionalUrl(string? url, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var trimmed = url.Trim();
        if (trimmed.Length > maxLength)
        {
            trimmed = trimmed[..maxLength];
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new DomainException("public_seo.invalid_url", "URL must be an absolute http or https address.");
        }

        return uri.ToString();
    }

    public static string SuggestDescription(string? plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText))
        {
            return string.Empty;
        }

        var normalized = CollapseWhitespace(plainText);
        if (normalized.Length <= SuggestedDescriptionLength)
        {
            return normalized;
        }

        var cut = normalized[..SuggestedDescriptionLength];
        var lastSpace = cut.LastIndexOf(' ');
        if (lastSpace > SuggestedDescriptionLength / 2)
        {
            cut = cut[..lastSpace];
        }

        return cut.TrimEnd() + "…";
    }

    public static string DocsCanonicalPath(string spaceKey, string slug) =>
        $"/docs/{Uri.EscapeDataString(spaceKey.Trim())}/{Uri.EscapeDataString(slug.Trim())}";

    public static string ResolveSeoTitle(string pageTitle, string? settingsSeoTitle) =>
        string.IsNullOrWhiteSpace(settingsSeoTitle) ? pageTitle : settingsSeoTitle.Trim();

    public static string ResolveDescription(string pageTitle, string? metaDescription, string plainText) =>
        !string.IsNullOrWhiteSpace(metaDescription)
            ? metaDescription.Trim()
            : string.IsNullOrWhiteSpace(SuggestDescription(plainText))
                ? pageTitle
                : SuggestDescription(plainText);

    public static string? ResolveOgImageUrl(string? pageOgImageUrl, string? portalDefaultOgImageUrl, string? firstAttachmentTokenPath)
    {
        if (!string.IsNullOrWhiteSpace(pageOgImageUrl))
        {
            return pageOgImageUrl.Trim();
        }

        if (!string.IsNullOrWhiteSpace(portalDefaultOgImageUrl))
        {
            return portalDefaultOgImageUrl.Trim();
        }

        return firstAttachmentTokenPath;
    }

    public static string BuildRobotsContent(bool allowIndexing, bool noArchive, bool isPreview)
    {
        var parts = new List<string>(4);
        if (!allowIndexing || isPreview)
        {
            parts.Add("noindex");
            parts.Add("nofollow");
        }
        else
        {
            parts.Add("index");
            parts.Add("follow");
        }

        if (noArchive)
        {
            parts.Add("noarchive");
        }

        return string.Join(',', parts);
    }

    public static Guid? FindFirstImageAttachmentId(JsonElement? body)
    {
        if (body is not { } root || !root.TryGetProperty("doc", out var doc))
        {
            return null;
        }

        return WalkForImage(doc);
    }

    public static int CountImagesMissingAlt(JsonElement? body) =>
        body is { } root && root.TryGetProperty("doc", out var doc) ? CountImagesMissingAlt(doc) : 0;

    public static (int TitleLength, bool TitleLong, int DescriptionLength, bool DescriptionShort, bool DescriptionLong) MeasureDisplayLengths(
        string? seoTitle,
        string pageTitle,
        string? metaDescription,
        string? suggestedDescription)
    {
        var title = ResolveSeoTitle(pageTitle, seoTitle);
        var desc = string.IsNullOrWhiteSpace(metaDescription)
            ? (suggestedDescription ?? string.Empty)
            : metaDescription.Trim();
        var titleLen = title.Length;
        var descLen = desc.Length;
        return (
            titleLen,
            titleLen > RecommendedTitleDisplayLength,
            descLen,
            descLen > 0 && descLen < 50,
            descLen > RecommendedDescriptionDisplayLength);
    }

    private static int CountImagesMissingAlt(JsonElement node)
    {
        var missing = 0;
        WalkImagesMissingAlt(node, ref missing);
        return missing;
    }

    private static void WalkImagesMissingAlt(JsonElement node, ref int missing)
    {
        if (node.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (node.TryGetProperty("type", out var typeEl) && typeEl.GetString() == "image"
            && node.TryGetProperty("attrs", out var attrs))
        {
            var alt = attrs.TryGetProperty("alt", out var altEl) ? altEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(alt))
            {
                missing++;
            }
        }

        if (node.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in content.EnumerateArray())
            {
                WalkImagesMissingAlt(child, ref missing);
            }
        }
    }

    private static Guid? WalkForImage(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("type", out var typeEl) && typeEl.GetString() == "image"
                && node.TryGetProperty("attrs", out var attrs)
                && attrs.TryGetProperty("attachmentId", out var idEl)
                && Guid.TryParse(idEl.GetString(), out var id))
            {
                return id;
            }

            if (node.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in content.EnumerateArray())
                {
                    var found = WalkForImage(child);
                    if (found is not null)
                    {
                        return found;
                    }
                }
            }
        }

        return null;
    }

    private static string CollapseWhitespace(string text)
    {
        var sb = new StringBuilder(text.Length);
        var inWs = false;
        foreach (var c in text.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                if (!inWs)
                {
                    sb.Append(' ');
                    inWs = true;
                }
            }
            else
            {
                sb.Append(c);
                inWs = false;
            }
        }

        return sb.ToString();
    }
}