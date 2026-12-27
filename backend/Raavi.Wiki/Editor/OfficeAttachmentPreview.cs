using System.Net;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using Ganss.Xss;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using A = DocumentFormat.OpenXml.Drawing;

namespace Raavi.Wiki.Editor;

/// <summary>Renders Office Open XML attachments (Word/Excel/PowerPoint) to a sandboxed HTML preview.</summary>
public static class OfficeAttachmentPreview
{
    public const long MaxBytes = DocumentFileImporter.MaxBytes;

    public const string PreviewContentSecurityPolicy =
        "default-src 'none'; style-src 'unsafe-inline'; img-src data:; frame-ancestors 'none'; sandbox";

    private const int MaxSpreadsheetSheets = 12;
    private const int MaxSpreadsheetRows = 120;
    private const int MaxSpreadsheetColumns = 40;
    private const int MaxEmbeddedImages = 24;
    private const long MaxEmbeddedImageBytes = 2 * 1024 * 1024;
    private const long MaxTotalEmbeddedImageBytes = 8 * 1024 * 1024;

    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    public static bool IsOfficeOpenXml(string fileName, string mediaType)
    {
        var ext = Path.GetExtension(fileName);
        if (ext.Equals(".docx", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return mediaType.Equals("application/vnd.openxmlformats-officedocument.wordprocessingml.document", StringComparison.OrdinalIgnoreCase)
            || mediaType.Equals("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", StringComparison.OrdinalIgnoreCase)
            || mediaType.Equals("application/vnd.openxmlformats-officedocument.presentationml.presentation", StringComparison.OrdinalIgnoreCase);
    }

    public static Result<string> RenderHtml(ReadOnlyMemory<byte> data, string fileName)
    {
        if (data.Length == 0)
        {
            return Result<string>.Failure(new Error("office.preview_empty", "The file is empty.", ErrorKind.Validation));
        }

        if (data.Length > MaxBytes)
        {
            return Result<string>.Failure(new Error("office.preview_too_large", "The file is too large to preview.", ErrorKind.Validation));
        }

        if (!IsOfficeOpenXml(fileName, Attachment.ResolveMediaType(fileName, data.Span)))
        {
            return Result<string>.Failure(new Error("office.preview_unsupported", "This Office format cannot be previewed.", ErrorKind.Validation));
        }

        try
        {
            using var ms = new MemoryStream(data.ToArray(), writable: false);
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var body = ext switch
            {
                ".docx" => RenderDocx(ms),
                ".xlsx" => RenderXlsx(ms),
                ".pptx" => RenderPptx(ms),
                _ => string.Empty,
            };

            if (string.IsNullOrWhiteSpace(body))
            {
                return Result<string>.Failure(new Error("office.preview_no_content", "No previewable content was found.", ErrorKind.Validation));
            }

            var html = WrapPage(WebUtility.HtmlEncode(Path.GetFileName(fileName)), body);
            return Result<string>.Success(Sanitizer.Sanitize(html));
        }
        catch (Exception)
        {
            return Result<string>.Failure(new Error("office.preview_failed", "The Office file could not be read.", ErrorKind.Validation));
        }
    }

    private sealed class PreviewImageBudget
    {
        public int Count;
        public long TotalBytes;
        public bool Truncated;
    }

    private static string RenderDocx(Stream stream)
    {
        using var doc = WordprocessingDocument.Open(stream, false);
        var main = doc.MainDocumentPart;
        var body = main?.Document?.Body;
        if (body is null)
        {
            return string.Empty;
        }

        var budget = new PreviewImageBudget();
        var sb = new StringBuilder();
        foreach (var element in body.Elements())
        {
            switch (element)
            {
                case Paragraph para:
                    RenderParagraph(para, main, sb, budget);
                    break;
                case DocumentFormat.OpenXml.Wordprocessing.Table table:
                    AppendWordTable(table, main, sb, budget);
                    break;
            }
        }

        if (budget.Truncated)
        {
            sb.Append("<p class=\"muted\">…</p>");
        }

        return sb.ToString();
    }

    private static void RenderParagraph(Paragraph para, MainDocumentPart? main, StringBuilder sb, PreviewImageBudget budget)
    {
        var inner = new StringBuilder();
        CollectParagraphContent(para, main, inner, budget);
        if (inner.Length == 0)
        {
            return;
        }

        var level = HeadingLevel(para);
        if (level is >= 1 and <= 6)
        {
            sb.Append("<h").Append(level).Append('>').Append(inner).Append("</h").Append(level).Append('>');
        }
        else
        {
            sb.Append("<p>").Append(inner).Append("</p>");
        }
    }

    private static void CollectParagraphContent(Paragraph para, MainDocumentPart? main, StringBuilder sb, PreviewImageBudget budget)
    {
        foreach (var run in para.Elements<DocumentFormat.OpenXml.Wordprocessing.Run>())
        {
            foreach (var text in run.Elements<DocumentFormat.OpenXml.Wordprocessing.Text>())
            {
                if (!string.IsNullOrEmpty(text.Text))
                {
                    sb.Append(WebUtility.HtmlEncode(text.Text));
                }
            }

            foreach (var drawing in run.Elements<DocumentFormat.OpenXml.Wordprocessing.Drawing>())
            {
                AppendDrawings(drawing, main, sb, budget);
            }
        }

        foreach (var drawing in para.Elements<DocumentFormat.OpenXml.Wordprocessing.Drawing>())
        {
            AppendDrawings(drawing, main, sb, budget);
        }
    }

    private static void AppendDrawings(OpenXmlElement drawing, MainDocumentPart? main, StringBuilder sb, PreviewImageBudget budget)
    {
        if (main is null)
        {
            return;
        }

        AppendEmbeddedBlips(main, drawing, sb, budget);
    }

    private static void AppendEmbeddedBlips(OpenXmlPartContainer container, OpenXmlElement root, StringBuilder sb, PreviewImageBudget budget)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var blip in root.Descendants<A.Blip>())
        {
            if (blip.Embed?.Value is not { } id || !seen.Add(id))
            {
                continue;
            }

            TryEmbedImage(container, id, sb, budget);
        }
    }

    private static void TryEmbedImage(OpenXmlPartContainer? container, string relationshipId, StringBuilder sb, PreviewImageBudget budget)
    {
        if (container is null || budget.Count >= MaxEmbeddedImages)
        {
            budget.Truncated = true;
            return;
        }

        try
        {
            if (container.GetPartById(relationshipId) is not ImagePart imagePart)
            {
                return;
            }

            using var imgStream = imagePart.GetStream(FileMode.Open, FileAccess.Read);
            using var ms = new MemoryStream();
            imgStream.CopyTo(ms);
            var bytes = ms.ToArray();
            if (bytes.Length == 0 || bytes.Length > MaxEmbeddedImageBytes)
            {
                budget.Truncated = true;
                return;
            }

            if (budget.TotalBytes + bytes.Length > MaxTotalEmbeddedImageBytes)
            {
                budget.Truncated = true;
                return;
            }

            var mime = Attachment.Sniff(bytes);
            if (!Attachment.IsSafeRasterImage(mime))
            {
                return;
            }

            budget.Count++;
            budget.TotalBytes += bytes.Length;
            sb.Append("<img class=\"embed-img\" src=\"data:")
                .Append(mime)
                .Append(";base64,")
                .Append(Convert.ToBase64String(bytes))
                .Append("\" alt=\"\" loading=\"lazy\"/>");
        }
        catch (OpenXmlPackageException)
        {
            budget.Truncated = true;
        }
        catch (InvalidOperationException)
        {
            budget.Truncated = true;
        }
    }

    private static void AppendWordTable(DocumentFormat.OpenXml.Wordprocessing.Table table, MainDocumentPart? main, StringBuilder sb, PreviewImageBudget budget)
    {
        sb.Append("<table><tbody>");
        foreach (var row in table.Elements<TableRow>())
        {
            sb.Append("<tr>");
            foreach (var cell in row.Elements<TableCell>())
            {
                sb.Append("<td>");
                var paras = cell.Elements<Paragraph>().ToList();
                if (paras.Count == 0)
                {
                    sb.Append(WebUtility.HtmlEncode(cell.InnerText?.Trim() ?? string.Empty));
                }
                else
                {
                    foreach (var p in paras)
                    {
                        var inner = new StringBuilder();
                        CollectParagraphContent(p, main, inner, budget);
                        if (inner.Length > 0)
                        {
                            sb.Append("<p>").Append(inner).Append("</p>");
                        }
                    }
                }

                sb.Append("</td>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</tbody></table>");
    }

    private static int? HeadingLevel(Paragraph para)
    {
        var style = para.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
        if (!string.IsNullOrEmpty(style))
        {
            if (style.Contains("Title", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            if (style.Contains("Heading", StringComparison.OrdinalIgnoreCase))
            {
                for (var i = 1; i <= 6; i++)
                {
                    if (style.Contains(i.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal))
                    {
                        return i;
                    }
                }
            }
        }

        var outline = para.ParagraphProperties?.OutlineLevel?.Val;
        if (outline is not null)
        {
            var lvl = outline.Value + 1;
            if (lvl is >= 1 and <= 6)
            {
                return lvl;
            }
        }

        return null;
    }

    private static string RenderXlsx(Stream stream)
    {
        using var doc = SpreadsheetDocument.Open(stream, false);
        var wb = doc.WorkbookPart;
        var sheets = wb?.Workbook?.Sheets?.Elements<Sheet>().ToList();
        if (wb is null || sheets is null || sheets.Count == 0)
        {
            return string.Empty;
        }

        var sst = wb.SharedStringTablePart;
        var budget = new PreviewImageBudget();
        var sb = new StringBuilder();
        var sheetIndex = 0;
        foreach (var sheet in sheets)
        {
            if (sheetIndex++ >= MaxSpreadsheetSheets)
            {
                sb.Append("<p class=\"muted\">…</p>");
                break;
            }

            if (wb.GetPartById(sheet.Id!) is not WorksheetPart wsPart)
            {
                continue;
            }

            if (wsPart.Worksheet is not { } worksheet)
            {
                continue;
            }

            var sheetData = worksheet.Elements<SheetData>().FirstOrDefault();
            var imageGallery = new StringBuilder();
            AppendWorksheetImages(wsPart, imageGallery, budget);
            var hasRows = sheetData?.Elements<Row>().Any() == true;
            if (!hasRows && imageGallery.Length == 0)
            {
                continue;
            }

            sb.Append("<section class=\"sheet-block\">");
            sb.Append("<h2 class=\"sheet\">").Append(WebUtility.HtmlEncode(sheet.Name?.Value ?? $"Sheet {sheetIndex}")).Append("</h2>");
            if (hasRows && sheetData is not null)
            {
                sb.Append("<table><tbody>");
                var rowCount = 0;
                foreach (var row in sheetData.Elements<Row>())
                {
                    if (rowCount++ >= MaxSpreadsheetRows)
                    {
                        sb.Append("<tr><td colspan=\"3\" class=\"muted\">…</td></tr>");
                        break;
                    }

                    sb.Append("<tr>");
                    var colCount = 0;
                    foreach (var cell in row.Elements<Cell>())
                    {
                        if (colCount++ >= MaxSpreadsheetColumns)
                        {
                            sb.Append("<td class=\"muted\">…</td>");
                            break;
                        }

                        sb.Append("<td>").Append(WebUtility.HtmlEncode(ReadCell(cell, sst))).Append("</td>");
                    }

                    sb.Append("</tr>");
                }

                sb.Append("</tbody></table>");
            }

            if (imageGallery.Length > 0)
            {
                sb.Append("<h3 class=\"sheet-images-title\">Images</h3><div class=\"sheet-images\">").Append(imageGallery).Append("</div>");
            }

            sb.Append("</section>");
        }

        if (budget.Truncated)
        {
            sb.Append("<p class=\"muted\">…</p>");
        }

        return sb.ToString();
    }

    private static void AppendWorksheetImages(WorksheetPart wsPart, StringBuilder sb, PreviewImageBudget budget)
    {
        if (wsPart.DrawingsPart?.WorksheetDrawing is not { } drawing)
        {
            return;
        }

        AppendEmbeddedBlips(wsPart.DrawingsPart, drawing, sb, budget);
    }

    private static string ReadCell(Cell cell, SharedStringTablePart? sst)
    {
        var raw = cell.CellValue?.Text;
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        if (cell.DataType?.Value == CellValues.SharedString && sst?.SharedStringTable is not null)
        {
            if (int.TryParse(raw, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var index)
                && index >= 0 && index < sst.SharedStringTable.ChildElements.Count)
            {
                return sst.SharedStringTable.ElementAt(index).InnerText ?? string.Empty;
            }
        }

        return raw;
    }

    private static string RenderPptx(Stream stream)
    {
        using var doc = PresentationDocument.Open(stream, false);
        var presentation = doc.PresentationPart?.Presentation;
        if (presentation?.SlideIdList is null)
        {
            return string.Empty;
        }

        var budget = new PreviewImageBudget();
        var sb = new StringBuilder();
        var slideIndex = 0;
        foreach (var slideId in presentation.SlideIdList.Elements<SlideId>())
        {
            slideIndex++;
            if (doc.PresentationPart!.GetPartById(slideId.RelationshipId!) is not SlidePart slidePart)
            {
                continue;
            }

            if (slidePart.Slide is not { } slideRoot)
            {
                continue;
            }

            var images = new StringBuilder();
            AppendEmbeddedBlips(slidePart, slideRoot, images, budget);
            var lines = slideRoot.Descendants<A.Text>().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (images.Length == 0 && lines.Count == 0)
            {
                continue;
            }

            sb.Append("<section class=\"slide\"><h2>").Append(WebUtility.HtmlEncode($"Slide {slideIndex}")).Append("</h2>");
            if (images.Length > 0)
            {
                sb.Append("<div class=\"slide-images\">").Append(images).Append("</div>");
            }

            if (lines.Count > 0)
            {
                sb.Append("<ul>");
                foreach (var line in lines)
                {
                    sb.Append("<li>").Append(WebUtility.HtmlEncode(line.Trim())).Append("</li>");
                }

                sb.Append("</ul>");
            }

            sb.Append("</section>");
        }

        if (budget.Truncated)
        {
            sb.Append("<p class=\"muted\">…</p>");
        }

        return sb.ToString();
    }

    private static string WrapPage(string title, string body) =>
        "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>"
        + title
        + "</title><style>"
        + "body{font-family:system-ui,sans-serif;margin:0;padding:1rem 1.25rem;line-height:1.5;color:#111;background:#fff;}"
        + "h1{font-size:1.1rem;margin:0 0 1rem;font-weight:600;}"
        + "h2{font-size:1rem;margin:1rem 0 .5rem;}"
        + "p{margin:.5rem 0;}"
        + "table{border-collapse:collapse;width:100%;margin:.75rem 0;font-size:.9rem;}"
        + "td,th{border:1px solid #ccc;padding:.25rem .5rem;vertical-align:top;}"
        + ".sheet{font-weight:600;}"
        + ".sheet-block{margin-block-end:1.25rem;}"
        + ".sheet-images-title{font-size:.95rem;margin:.75rem 0 .35rem;font-weight:600;}"
        + ".sheet-images,.slide-images{display:flex;flex-wrap:wrap;gap:.5rem;margin:.5rem 0;}"
        + ".slide{border-block-start:1px solid #ddd;padding-block-start:.75rem;margin-block-start:.75rem;}"
        + ".embed-img{display:block;max-inline-size:min(100%,22rem);block-size:auto;margin:0;border:1px solid #ddd;border-radius:4px;}"
        + ".muted{color:#666;font-style:italic;}"
        + "ul{margin:.25rem 0 .5rem 1.25rem;padding:0;}"
        + "</style></head><body><h1>"
        + title
        + "</h1>"
        + body
        + "</body></html>";

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "html", "head", "body", "meta", "title", "style",
                "h1", "h2", "h3", "h4", "h5", "h6", "p", "img", "div",
                "table", "tbody", "tr", "td", "th", "ul", "ol", "li", "section", "span", "strong", "em", "br",
            },
            AllowedAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "charset", "class", "src", "alt", "loading" },
        });
        sanitizer.AllowedSchemes.Add("data");
        return sanitizer;
    }
}