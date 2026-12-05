using System.Text;
using System.Text.Json.Nodes;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using UglyToad.PdfPig;

namespace Raavi.Wiki.Editor;

/// <summary>Converts uploaded PDF or Word (.docx) files into a validated <see cref="RaaviDocument"/> for new-page creation.</summary>
public static class DocumentFileImporter
{
    public const long MaxBytes = 25 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".docx" };

    public static Result<DocumentFileImportResult> Import(Stream stream, string fileName, long declaredLength)
    {
        if (declaredLength <= 0)
        {
            return Result<DocumentFileImportResult>.Failure(new Error("import.empty_file", "The file is empty.", ErrorKind.Validation));
        }

        if (declaredLength > MaxBytes)
        {
            return Result<DocumentFileImportResult>.Failure(new Error("import.file_too_large", "The file is too large to import.", ErrorKind.Validation));
        }

        var ext = Path.GetExtension(fileName ?? string.Empty);
        if (!AllowedExtensions.Contains(ext))
        {
            return Result<DocumentFileImportResult>.Failure(
                new Error("import.unsupported_format", "Only PDF (.pdf) and Word (.docx) files are supported.", ErrorKind.Validation));
        }

        var title = CleanTitle(Path.GetFileNameWithoutExtension(fileName ?? "Page"));
        var warnings = new List<string>();

        try
        {
            RaaviDocument document;
            if (ext.Equals(".docx", StringComparison.OrdinalIgnoreCase))
            {
                (title, document) = ImportDocx(stream, title, warnings);
            }
            else
            {
                document = ImportPdf(stream, warnings);
            }

            if (string.IsNullOrWhiteSpace(document.PlainText))
            {
                return Result<DocumentFileImportResult>.Failure(new Error("import.no_text", "No readable text was found in the file.", ErrorKind.Validation));
            }

            var body = JsonNode.Parse(document.Json)!.AsObject();
            return Result<DocumentFileImportResult>.Success(new DocumentFileImportResult(title, body, warnings));
        }
        catch (DomainException ex)
        {
            return Result<DocumentFileImportResult>.Failure(new Error("import.parse_failed", ex.Message, ErrorKind.Validation));
        }
        catch (Exception)
        {
            return Result<DocumentFileImportResult>.Failure(new Error("import.parse_failed", "The file could not be read.", ErrorKind.Validation));
        }
    }

    private static RaaviDocument ImportPdf(Stream stream, List<string> warnings)
    {
        warnings.Add("pdf.structure");
        var sb = new StringBuilder();
        using var pdf = PdfDocument.Open(stream);
        foreach (var page in pdf.GetPages())
        {
            var text = page.Text;
            if (!string.IsNullOrWhiteSpace(text))
            {
                if (sb.Length > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(text.Trim());
            }
        }

        var raw = sb.ToString();
        if (PdfExtractedTextNormalizer.TryNormalize(ref raw))
        {
            warnings.Add("pdf.rtl_reordered");
        }

        return RaaviDocument.FromPlainText(raw);
    }

    private static (string Title, RaaviDocument Document) ImportDocx(Stream stream, string fallbackTitle, List<string> warnings)
    {
        using var doc = WordprocessingDocument.Open(stream, false);
        var props = doc.PackageProperties;
        var title = string.IsNullOrWhiteSpace(props?.Title) ? fallbackTitle : CleanTitle(props!.Title!);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body is null)
        {
            return (title, RaaviDocument.Empty);
        }

        var blocks = new JsonArray();
        foreach (var element in body.Elements())
        {
            if (element is not Paragraph para)
            {
                continue;
            }

            var text = para.InnerText?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                continue;
            }

            var level = HeadingLevel(para);
            if (level is >= 1 and <= 6)
            {
                blocks.Add(HeadingBlock(level.Value, text));
            }
            else
            {
                blocks.Add(ParagraphBlock(text));
            }
        }

        warnings.Add("docx.formatting");
        if (blocks.Count == 0)
        {
            return (title, RaaviDocument.Empty);
        }

        var envelope = new JsonObject
        {
            ["schema"] = RaaviDocument.SchemaName,
            ["schemaVersion"] = RaaviDocument.CurrentSchemaVersion,
            ["doc"] = new JsonObject { ["type"] = "doc", ["content"] = blocks },
        };
        using var parsed = System.Text.Json.JsonDocument.Parse(envelope.ToJsonString());
        return (title, RaaviDocument.Parse(parsed.RootElement));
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

            if (style.Contains("Heading", StringComparison.OrdinalIgnoreCase) || style.Contains("heading", StringComparison.Ordinal))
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

    private static JsonObject HeadingBlock(int level, string text) => new()
    {
        ["type"] = "heading",
        ["attrs"] = new JsonObject { ["textAlign"] = null, ["level"] = level, ["dir"] = null },
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
    };

    private static JsonObject ParagraphBlock(string text) => new()
    {
        ["type"] = "paragraph",
        ["attrs"] = new JsonObject { ["textAlign"] = null, ["dir"] = null },
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
    };

    private static string CleanTitle(string value)
    {
        var t = value.Trim();
        return t.Length > 255 ? t[..255] : (t.Length > 0 ? t : "Page");
    }
}

public sealed record DocumentFileImportResult(string Title, JsonObject BodyEnvelope, IReadOnlyList<string> Warnings);