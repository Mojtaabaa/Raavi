using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Raavi.Application.Common;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.Application;

/// <summary>Server-rendered HTML for public documentation pages (SEO / crawlers / document navigation).</summary>
public sealed class PublicDocumentationHtmlService(PublicDocumentationService docs, DocumentHtmlRenderer renderer)
{
    private static readonly HtmlEncoder Enc = HtmlEncoder.Create(UnicodeRanges.All);

    public async Task<Result<string>> RenderPageHtmlAsync(
        string spaceKey,
        string slug,
        string? previewToken,
        string origin,
        string pathBase,
        CancellationToken ct)
    {
        var page = await docs.GetPageAsync(spaceKey, slug, previewToken, ct).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<string>.Failure(page.Error!);
        }

        var dto = page.Value;
        var seo = dto.Seo;
        var apiBase = $"{origin.TrimEnd('/')}{pathBase}/api/v1/public/docs";
        var canonical = !string.IsNullOrWhiteSpace(seo.CanonicalUrlOverride)
            ? seo.CanonicalUrlOverride!.Trim()
            : $"{origin.TrimEnd('/')}{pathBase}{seo.CanonicalPath}";
        var ogImage = ResolveOgImageAbsolute(seo, origin, pathBase, apiBase);
        var robots = PublicPageSeoHelper.BuildRobotsContent(seo.AllowSearchIndexing, seo.NoArchive, dto.IsPreview);
        var bodyHtml = RenderBodyHtml(dto, apiBase);
        var jsonLd = BuildJsonLd(seo, canonical, dto.Breadcrumbs, origin, pathBase, spaceKey, dto.Title);
        var lang = string.IsNullOrWhiteSpace(seo.Locale) ? "fa" : seo.Locale;
        var title = Enc.Encode($"{seo.SeoTitle} · {seo.SiteName}");
        var desc = Enc.Encode(seo.Description);

        var sb = new StringBuilder(16_384);
        sb.Append("<!DOCTYPE html><html lang=\"").Append(Enc.Encode(lang)).Append("\"><head><meta charset=\"utf-8\"/>");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"/>");
        sb.Append("<title>").Append(title).Append("</title>");
        sb.Append("<meta name=\"description\" content=\"").Append(desc).Append("\"/>");
        sb.Append("<meta name=\"robots\" content=\"").Append(Enc.Encode(robots)).Append("\"/>");
        sb.Append("<link rel=\"canonical\" href=\"").Append(Enc.Encode(canonical)).Append("\"/>");
        sb.Append("<meta property=\"og:type\" content=\"article\"/>");
        sb.Append("<meta property=\"og:title\" content=\"").Append(Enc.Encode(seo.SeoTitle)).Append("\"/>");
        sb.Append("<meta property=\"og:description\" content=\"").Append(desc).Append("\"/>");
        sb.Append("<meta property=\"og:url\" content=\"").Append(Enc.Encode(canonical)).Append("\"/>");
        sb.Append("<meta property=\"og:site_name\" content=\"").Append(Enc.Encode(seo.SiteName)).Append("\"/>");
        if (ogImage is not null)
        {
            sb.Append("<meta property=\"og:image\" content=\"").Append(Enc.Encode(ogImage)).Append("\"/>");
            sb.Append("<meta name=\"twitter:card\" content=\"summary_large_image\"/>");
            sb.Append("<meta name=\"twitter:image\" content=\"").Append(Enc.Encode(ogImage)).Append("\"/>");
        }
        else
        {
            sb.Append("<meta name=\"twitter:card\" content=\"summary\"/>");
        }

        sb.Append("<meta name=\"twitter:title\" content=\"").Append(Enc.Encode(seo.SeoTitle)).Append("\"/>");
        sb.Append("<meta name=\"twitter:description\" content=\"").Append(desc).Append("\"/>");
        sb.Append("<script type=\"application/ld+json\">").Append(jsonLd).Append("</script>");
        sb.Append("<style>body{font-family:system-ui,sans-serif;margin:1.5rem;max-width:52rem;line-height:1.6}header{margin-block-end:1rem}.raavi-ssr-nav a{color:inherit}</style>");
        sb.Append("</head><body>");
        sb.Append("<header class=\"raavi-ssr-nav\"><a href=\"").Append(Enc.Encode($"{pathBase}/docs/{spaceKey}")).Append("\">")
            .Append(Enc.Encode(seo.SiteName)).Append("</a></header>");
        if (dto.Breadcrumbs.Count > 0)
        {
            sb.Append("<nav aria-label=\"Breadcrumb\"><ol>");
            foreach (var c in dto.Breadcrumbs)
            {
                sb.Append("<li><a href=\"").Append(Enc.Encode($"{pathBase}/docs/{spaceKey}/{c.Slug}")).Append("\">")
                    .Append(Enc.Encode(c.Title)).Append("</a></li>");
            }

            sb.Append("<li aria-current=\"page\">").Append(Enc.Encode(dto.Title)).Append("</li></ol></nav>");
        }

        sb.Append("<main><h1>").Append(Enc.Encode(dto.Title)).Append("</h1>");
        sb.Append(bodyHtml);
        sb.Append("</main></body></html>");
        return Result<string>.Success(sb.ToString());
    }

    private string RenderBodyHtml(PublicPageDto dto, string publicDocsApiBase)
    {
        if (dto.Body is not { } bodyEl)
        {
            return string.Empty;
        }

        var node = JsonNode.Parse(bodyEl.GetRawText()) as JsonObject;
        if (node is null || node["doc"] is not JsonObject doc)
        {
            return string.Empty;
        }

        var html = renderer.Render(doc);
        return RewriteAttachmentUrls(html, dto.AttachmentTokens, publicDocsApiBase);
    }

    private static string RewriteAttachmentUrls(string html, IReadOnlyDictionary<string, string> tokens, string publicDocsApiBase)
    {
        if (tokens.Count == 0)
        {
            return html;
        }

        foreach (var (idN, token) in tokens)
        {
            if (!Guid.TryParseExact(idN, "N", out var id))
            {
                continue;
            }

            var replacement = $"{publicDocsApiBase}/attachments/{WebUtility.UrlEncode(token)}";
            html = html.Replace($"/api/v1/attachments/{id:D}", replacement, StringComparison.OrdinalIgnoreCase);
            html = html.Replace($"/api/v1/attachments/{id:N}", replacement, StringComparison.OrdinalIgnoreCase);
        }

        return html;
    }

    private static string? ResolveOgImageAbsolute(PublicPageSeoDto seo, string origin, string pathBase, string publicDocsApiBase)
    {
        if (!string.IsNullOrWhiteSpace(seo.OgImageUrl))
        {
            return seo.OgImageUrl;
        }

        if (!string.IsNullOrWhiteSpace(seo.OgImageAttachmentPath))
        {
            return $"{origin.TrimEnd('/')}{pathBase}{seo.OgImageAttachmentPath}";
        }

        return null;
    }

    private static string BuildJsonLd(
        PublicPageSeoDto seo,
        string canonical,
        IReadOnlyList<PublicBreadcrumbDto> crumbs,
        string origin,
        string pathBase,
        string spaceKey,
        string pageTitle)
    {
        var baseUrl = origin.TrimEnd('/') + pathBase;
        var items = new List<object>(crumbs.Count + 1);
        var pos = 1;
        foreach (var c in crumbs)
        {
            items.Add(new Dictionary<string, object?>
            {
                ["@type"] = "ListItem",
                ["position"] = pos++,
                ["name"] = c.Title,
                ["item"] = $"{baseUrl}{PublicPageSeoHelper.DocsCanonicalPath(spaceKey, c.Slug)}",
            });
        }

        items.Add(new Dictionary<string, object?>
        {
            ["@type"] = "ListItem",
            ["position"] = pos,
            ["name"] = pageTitle,
            ["item"] = canonical,
        });

        var graph = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "WebPage",
            ["name"] = seo.SeoTitle,
            ["description"] = seo.Description,
            ["url"] = canonical,
            ["inLanguage"] = seo.Locale,
            ["dateModified"] = seo.DateModified?.ToString("O"),
            ["breadcrumb"] = new Dictionary<string, object?>
            {
                ["@type"] = "BreadcrumbList",
                ["itemListElement"] = items,
            },
        };

        return JsonSerializer.Serialize(graph);
    }
}