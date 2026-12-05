using System.Text.Json.Nodes;
using Raavi.Wiki.Editor;

namespace Raavi.Tests.Wiki;

public sealed class DocumentDisplayEnricherTests
{
    private static readonly LinkPathRewrites.Rule[] Rules =
    [
        new("vianna", "https://svn.viannacloud.ir"),
    ];

    [Fact]
    public void Enrich_plain_text_and_existing_link_rewrites_href_for_display()
    {
        var doc = JsonNode.Parse("""
            {
              "type": "doc",
              "content": [{
                "type": "paragraph",
                "content": [
                  { "type": "text", "text": "see vianna/UI/a.html ok" },
                  {
                    "type": "text",
                    "text": "old",
                    "marks": [{ "type": "link", "attrs": { "href": "vianna/UI/b.html" } }]
                  }
                ]
              }]
            }
            """)!.AsObject();

        var outDoc = DocumentDisplayEnricher.Enrich(doc, Rules);
        var json = outDoc.ToJsonString();
        Assert.Contains("https://svn.viannacloud.ir/UI/a.html", json, StringComparison.Ordinal);
        Assert.Contains("https://svn.viannacloud.ir/UI/b.html", json, StringComparison.Ordinal);
    }
}