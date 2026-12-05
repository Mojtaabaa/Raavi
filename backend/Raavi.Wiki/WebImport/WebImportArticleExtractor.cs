using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Ganss.Xss;
using Microsoft.Extensions.Options;
using SmartReader;

namespace Raavi.Wiki.WebImport;

public sealed record ExtractedArticle(
    string? Title,
    string SanitizedHtml,
    string? Author,
    string? PublicationDate,
    string? ModifiedDate,
    string? MetaDescription,
    string? CanonicalUrl,
    string? SiteName,
    IReadOnlyList<string> Warnings,
    bool LowConfidence);

public sealed partial class WebImportArticleExtractor(IOptions<WebImportOptions> options)
{
    public ExtractedArticle Extract(string pageUrl, string html)
    {
        _ = options.Value.ExtractorVersion;
        var warnings = new List<string>();
        var reader = new Reader(pageUrl, html);
        var article = reader.GetArticle();
        var title = string.IsNullOrWhiteSpace(article.Title) ? null : article.Title.Trim();
        var contentHtml = article.Content ?? string.Empty;
        if (string.IsNullOrWhiteSpace(contentHtml) || contentHtml.Length < 80)
        {
            warnings.Add("web_import.extract_low_content");
        }

        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Add("img");
        sanitizer.AllowedTags.Add("table");
        sanitizer.AllowedTags.Add("thead");
        sanitizer.AllowedTags.Add("tbody");
        sanitizer.AllowedTags.Add("tr");
        sanitizer.AllowedTags.Add("th");
        sanitizer.AllowedTags.Add("td");
        sanitizer.AllowedTags.Add("colgroup");
        sanitizer.AllowedTags.Add("col");
        sanitizer.AllowedTags.Add("figure");
        sanitizer.AllowedTags.Add("figcaption");
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("http");
        sanitizer.AllowedSchemes.Add("https");
        sanitizer.AllowedAttributes.Add("dir");
        sanitizer.AllowedAttributes.Add("lang");
        var sanitized = sanitizer.Sanitize(contentHtml);

        var canonical = ExtractLink(html, "canonical");
        var author = article.Byline?.Trim();
        var low = warnings.Contains("web_import.extract_low_content") || string.IsNullOrWhiteSpace(sanitized);
        return new ExtractedArticle(
            title,
            sanitized,
            string.IsNullOrEmpty(author) ? null : author,
            null,
            null,
            article.Excerpt,
            canonical,
            null,
            warnings,
            low);
    }

    private static string? ExtractLink(string html, string rel)
    {
        var m = CanonicalLinkPattern().Match(html);
        while (m.Success)
        {
            if (m.Groups["rel"].Value.Equals(rel, StringComparison.OrdinalIgnoreCase))
            {
                return m.Groups["href"].Value;
            }

            m = m.NextMatch();
        }

        return null;
    }

    [GeneratedRegex(@"<link[^>]+rel=[""'](?<rel>[^""']+)[""'][^>]+href=[""'](?<href>[^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex CanonicalLinkPattern();
}