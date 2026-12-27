using System.Text;
using System.Text.Json.Nodes;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record PageExportResult(byte[] Data, string FileName, string ContentType);

/// <summary>
/// Exports a single page or an entire space to Word (.docx) or PDF-ready HTML.
/// PDF generation is browser-based: we return a styled HTML document with
/// <c>@media print</c> styles; the caller downloads it and the browser/OS prints to PDF.
/// Word export uses DocumentFormat.OpenXml.
/// </summary>
public sealed class PageExportService(WikiDbContext db, WikiAuthorizer authz, DocumentHtmlRenderer renderer, LinkPathRewriteCatalog pathRewrites)
{
    public async Task<Result<PageExportResult>> ExportPageAsync(Guid contentId, string format, CancellationToken ct)
    {
        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return Result<PageExportResult>.Failure(new Error("export.forbidden", "Active membership required.", ErrorKind.Forbidden));
        }

        var page = await db.Nodes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == contentId && c.DeletedAt == null, ct)
            .ConfigureAwait(false);

        if (page is null)
        {
            return Result<PageExportResult>.Failure(new Error("export.not_found", "Page not found.", ErrorKind.NotFound));
        }

        // ACL check via authz
        var viewable = await authz.FilterViewableAsync([(contentId, page.SpaceId)], ct).ConfigureAwait(false);
        if (!viewable.Contains(contentId))
        {
            return Result<PageExportResult>.Failure(new Error("export.forbidden", "You do not have permission to view this page.", ErrorKind.Forbidden));
        }

        // Load current version body
        string? contentJson = null;
        if (page.CurrentVersionId.HasValue)
        {
            contentJson = await db.PageVersions.AsNoTracking()
                .Where(v => v.Id == page.CurrentVersionId.Value)
                .Select(v => v.ContentJson)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        }

        var rules = await pathRewrites.RulesAsync(ct).ConfigureAwait(false);
        var html = RenderPageHtml(page.Title, contentJson, rules);

        return format.ToLowerInvariant() switch
        {
            "docx" or "word" => Result<PageExportResult>.Success(BuildDocx(page.Title, html)),
            _ => Result<PageExportResult>.Success(BuildPrintHtml(page.Title, html)),
        };
    }

    private string RenderPageHtml(string title, string? contentJson, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(contentJson))
            {
                return string.Empty;
            }

            var doc = System.Text.Json.JsonSerializer.Deserialize<JsonObject>(contentJson);
            return doc is not null ? renderer.Render(doc, pathRewrites: rules) : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static PageExportResult BuildPrintHtml(string title, string bodyHtml)
    {
        var encodedTitle = System.Net.WebUtility.HtmlEncode(title);
        const string css = """
                body { font-family: serif; max-width: 800px; margin: 2rem auto; color: #111; line-height: 1.6; }
                h1, h2, h3 { margin-block: 1.2em 0.4em; }
                pre { background: #f5f5f5; padding: 1em; overflow: auto; }
                code { font-family: monospace; font-size: 0.9em; }
                table { border-collapse: collapse; width: 100%; }
                th, td { border: 1px solid #ccc; padding: 0.4em 0.6em; }
                @media print { body { margin: 0; } }
            """;
        var html = $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>{encodedTitle}</title>
              <style>
            {css}
              </style>
            </head>
            <body>
              <h1>{encodedTitle}</h1>
              {bodyHtml}
            </body>
            </html>
            """;
        var bytes = Encoding.UTF8.GetBytes(html);
        return new PageExportResult(bytes, $"{Slugify(title)}.html", "text/html; charset=utf-8");
    }

    private static PageExportResult BuildDocx(string title, string bodyHtml)
    {
        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = doc.AddMainDocumentPart();
            var docBody = new Body();
            docBody.Append(new Paragraph(new Run(new RunProperties(new Bold()), new Text(title))));
            AppendDocxParagraphs(docBody, bodyHtml);
            docBody.Append(new Paragraph(new SectionProperties()));
            main.Document = new Document(docBody);
        }

        return new PageExportResult(ms.ToArray(), $"{Slugify(title)}.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document");
    }

    private static void AppendDocxParagraphs(Body docBody, string html)
    {
        // Strip HTML tags for a clean text representation in the Word doc.
        var text = StripTags(html);
        var paras = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var para in paras)
        {
            if (!string.IsNullOrWhiteSpace(para))
            {
                docBody.Append(new Paragraph(new Run(new Text(para))));
            }
        }
    }

    private static string StripTags(string html)
    {
        var sb = new StringBuilder();
        var inTag = false;
        foreach (var ch in html)
        {
            if (ch == '<') { inTag = true; continue; }
            if (ch == '>') { inTag = false; sb.Append(' '); continue; }
            if (!inTag) { sb.Append(ch); }
        }

        return sb.ToString();
    }

    private static string Slugify(string s) =>
        string.Join('-', s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
              .ToLowerInvariant()
              .TrimEnd('.');
}
