using System.Text.Json.Nodes;
using AngleSharp.Html.Parser;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.WebImport;

public sealed record HtmlConversionResult(RaaviDocument Document, IReadOnlyList<ParsedImageRef> Images);

public sealed record ParsedImageRef(int OrderIndex, string SourceUrl, string Alt);

/// <summary>Converts sanitized article HTML into validated Raavi Document JSON.</summary>
public sealed class HtmlToRaaviDocumentConverter
{
    private readonly HtmlParser _parser = new();

    public HtmlConversionResult Convert(string baseUrl, string html)
    {
        return ConvertWithParser(_parser, baseUrl, html);
    }

    internal static HtmlConversionResult ConvertWithParser(HtmlParser parser, string baseUrl, string html)
    {
        var document = parser.ParseDocument($"<div>{html}</div>");
        var bodyChildren = document.Body?.Children;
        var root = bodyChildren is { Length: > 0 } ? bodyChildren[0] : null;
        var content = new JsonArray();
        var images = new List<ParsedImageRef>();
        if (root is not null)
        {
            ConvertChildren(parser, root, content, images, baseUrl);
        }

        if (content.Count == 0)
        {
            content.Add(new JsonObject { ["type"] = "paragraph" });
        }

        using var parsed = System.Text.Json.JsonDocument.Parse(new JsonObject { ["type"] = "doc", ["content"] = content }.ToJsonString());
        var canonical = EditorSchema.Current.Canonicalize(parsed.RootElement);
        using var env = System.Text.Json.JsonDocument.Parse(new JsonObject
        {
            ["schema"] = RaaviDocument.SchemaName,
            ["schemaVersion"] = RaaviDocument.CurrentSchemaVersion,
            ["doc"] = canonical,
        }.ToJsonString());
        return new HtmlConversionResult(RaaviDocument.Parse(env.RootElement), images);
    }

    private static void ConvertChildren(HtmlParser parser, AngleSharp.Dom.INode parent, JsonArray output, List<ParsedImageRef> images, string baseUrl)
    {
        foreach (var child in parent.ChildNodes)
        {
            if (child is AngleSharp.Dom.IText nodeText)
            {
                var t = nodeText.TextContent;
                if (!string.IsNullOrWhiteSpace(t))
                {
                    output.Add(Paragraph(new JsonArray(new JsonObject { ["type"] = "text", ["text"] = t })));
                }

                continue;
            }

            if (child is not AngleSharp.Dom.IElement el)
            {
                continue;
            }

            switch (el.TagName.ToLowerInvariant())
            {
                case "h1":
                case "h2":
                case "h3":
                case "h4":
                case "h5":
                case "h6":
                    output.Add(Heading(el.TagName, InlineFromElement(el)));
                    break;
                case "p":
                    output.Add(Paragraph(InlineFromElement(el)));
                    break;
                case "blockquote":
                    output.Add(new JsonObject
                    {
                        ["type"] = "blockquote",
                        ["content"] = new JsonArray(Paragraph(InlineFromElement(el))),
                    });
                    break;
                case "ul":
                case "ol":
                    output.Add(List(el));
                    break;
                case "pre":
                    output.Add(CodeBlock(el.TextContent));
                    break;
                case "img":
                    AppendImage(el, output, images, baseUrl);
                    break;
                case "table":
                    AppendTable(el, output);
                    break;
                case "figure":
                    ConvertChildren(parser, el, output, images, baseUrl);
                    break;
                case "div":
                case "section":
                case "article":
                case "main":
                case "span":
                    ConvertChildren(parser, el, output, images, baseUrl);
                    break;
                default:
                    ConvertChildren(parser, el, output, images, baseUrl);
                    break;
            }
        }
    }

    private static JsonObject Heading(string tag, JsonArray inline) => new()
    {
        ["type"] = "heading",
        ["attrs"] = new JsonObject { ["level"] = int.Parse(tag[1..], System.Globalization.CultureInfo.InvariantCulture) },
        ["content"] = inline,
    };

    private static JsonObject Paragraph(JsonArray inline) => new() { ["type"] = "paragraph", ["content"] = inline };

    private static JsonObject CodeBlock(string code) => new()
    {
        ["type"] = "codeBlock",
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = code ?? string.Empty }),
    };

    private static JsonArray InlineFromElement(AngleSharp.Dom.IElement el)
    {
        var inline = new JsonArray();
        foreach (var child in el.ChildNodes)
        {
            if (child is AngleSharp.Dom.IText t)
            {
                AppendText(inline, t.TextContent);
            }
            else if (child is AngleSharp.Dom.IElement c)
            {
                switch (c.TagName.ToLowerInvariant())
                {
                    case "strong":
                    case "b":
                        inline.Add(Mark("bold", c.TextContent));
                        break;
                    case "em":
                    case "i":
                        inline.Add(Mark("italic", c.TextContent));
                        break;
                    case "code":
                        inline.Add(Mark("code", c.TextContent));
                        break;
                    case "a":
                        inline.Add(Link(c));
                        break;
                    default:
                        AppendText(inline, c.TextContent);
                        break;
                }
            }
        }

        if (inline.Count == 0)
        {
            inline.Add(new JsonObject { ["type"] = "text", ["text"] = string.Empty });
        }

        return inline;
    }

    private static void AppendText(JsonArray inline, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        inline.Add(new JsonObject { ["type"] = "text", ["text"] = text });
    }

    private static JsonObject Mark(string mark, string? text) => new()
    {
        ["type"] = "text",
        ["text"] = text ?? string.Empty,
        ["marks"] = new JsonArray(new JsonObject { ["type"] = mark }),
    };

    private static JsonObject Link(AngleSharp.Dom.IElement a)
    {
        var href = a.GetAttribute("href") ?? string.Empty;
        if (!Uri.TryCreate(href, UriKind.Absolute, out _) && !href.StartsWith('#'))
        {
            href = href.StartsWith('/') ? href : href;
        }

        return new JsonObject
        {
            ["type"] = "text",
            ["text"] = a.TextContent,
            ["marks"] = new JsonArray(new JsonObject
            {
                ["type"] = "link",
                ["attrs"] = new JsonObject { ["href"] = href },
            }),
        };
    }

    private static JsonObject List(AngleSharp.Dom.IElement list)
    {
        var items = new JsonArray();
        foreach (var li in list.QuerySelectorAll("li"))
        {
            items.Add(new JsonObject
            {
                ["type"] = "listItem",
                ["content"] = new JsonArray(Paragraph(InlineFromElement(li))),
            });
        }

        return new JsonObject
        {
            ["type"] = list.TagName.Equals("ol", StringComparison.OrdinalIgnoreCase) ? "orderedList" : "bulletList",
            ["content"] = items,
        };
    }

    private static void AppendImage(AngleSharp.Dom.IElement img, JsonArray output, List<ParsedImageRef> images, string baseUrl)
    {
        var src = img.GetAttribute("src");
        if (string.IsNullOrWhiteSpace(src))
        {
            return;
        }

        var resolved = ResolveUrl(baseUrl, src);
        if (resolved is null)
        {
            return;
        }

        var alt = img.GetAttribute("alt") ?? string.Empty;
        var order = images.Count;
        images.Add(new ParsedImageRef(order, resolved, alt));
        output.Add(new JsonObject
        {
            ["type"] = "image",
            ["attrs"] = new JsonObject { ["alt"] = alt.Length > 500 ? alt[..500] : alt },
        });
    }

    private static void AppendTable(AngleSharp.Dom.IElement table, JsonArray output)
    {
        var rows = new JsonArray();
        foreach (var tr in table.QuerySelectorAll("tr"))
        {
            var cells = new JsonArray();
            foreach (var cell in tr.Children.Where(c => c.TagName is "TD" or "TH"))
            {
                var isHeader = cell.TagName.Equals("th", StringComparison.OrdinalIgnoreCase);
                cells.Add(new JsonObject
                {
                    ["type"] = isHeader ? "tableHeader" : "tableCell",
                    ["attrs"] = new JsonObject { ["colspan"] = 1, ["rowspan"] = 1 },
                    ["content"] = new JsonArray(Paragraph(InlineFromElement(cell))),
                });
            }

            if (cells.Count > 0)
            {
                rows.Add(new JsonObject { ["type"] = "tableRow", ["content"] = cells });
            }
        }

        if (rows.Count == 0)
        {
            return;
        }

        output.Add(new JsonObject
        {
            ["type"] = "table",
            ["content"] = rows,
        });
    }

    private static string? ResolveUrl(string baseUrl, string src)
    {
        if (Uri.TryCreate(src, UriKind.Absolute, out var absolute))
        {
            return absolute.ToString();
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var page))
        {
            return null;
        }

        if (Uri.TryCreate(page, src, out var merged))
        {
            return merged.ToString();
        }

        return null;
    }
}