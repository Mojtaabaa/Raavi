using Raavi.Wiki.Domain;
using Raavi.Wiki.WebImport;

namespace Raavi.Tests.Wiki;

public sealed class HtmlToRaaviDocumentConverterTests
{
    [Fact]
    public void Converts_headings_paragraphs_and_links()
    {
        var html = "<h1>Title</h1><p>Hello <strong>world</strong> and <a href=\"https://example.com\">link</a>.</p>";
        var doc = new HtmlToRaaviDocumentConverter().Convert("https://example.com/post", html).Document;
        Assert.Contains("Title", doc.PlainText);
        Assert.Contains("world", doc.PlainText);
        _ = RaaviDocument.Parse(System.Text.Json.JsonDocument.Parse(doc.Json).RootElement);
    }
}