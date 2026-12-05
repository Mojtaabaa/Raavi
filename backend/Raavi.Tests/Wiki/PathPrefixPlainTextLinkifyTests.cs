using System.Text.Json.Nodes;
using Raavi.Wiki.Editor;

namespace Raavi.Tests.Wiki;

public sealed class PathPrefixPlainTextLinkifyTests
{
    private static readonly LinkPathRewrites.Rule[] Rules =
    [
        new("vianna", "https://svn.viannacloud.ir"),
        new("jira.viannacloud.ir/browse", "https://templar.viannacloud.ir/browse"),
    ];

    [Fact]
    public void Apply_wraps_plain_vianna_path_in_link_mark()
    {
        var doc = JsonNode.Parse("""
            {
              "type": "doc",
              "content": [{
                "type": "paragraph",
                "content": [{ "type": "text", "text": "see (vianna/UI/LMS/Teacher/Create-normal-exam.html) ok" }]
              }]
            }
            """)!.AsObject();

        var outDoc = PathPrefixPlainTextLinkify.Apply(doc, Rules);
        var inline = outDoc["content"]![0]!["content"]!.AsArray();
        var linkNode = inline.FirstOrDefault(n => n is JsonObject o && o["marks"] is JsonArray m && m.Any(x => (string?)x?["type"] == "link"));
        Assert.NotNull(linkNode);
        var href = (string)linkNode!["marks"]![0]!["attrs"]!["href"]!;
        Assert.Equal("vianna/UI/LMS/Teacher/Create-normal-exam.html", href);
        Assert.True(LinkPathRewrites.TryRewrite(Rules, href, out var abs));
        Assert.Equal("https://svn.viannacloud.ir/UI/LMS/Teacher/Create-normal-exam.html", abs);
    }

    [Fact]
    public void Apply_wraps_plain_jira_url_without_breaking_existing_link_marks()
    {
        var doc = JsonNode.Parse("""
            {
              "type": "doc",
              "content": [{
                "type": "paragraph",
                "content": [
                  { "type": "text", "text": "ref http://jira.viannacloud.ir/browse/LMS-1 end" }
                ]
              }]
            }
            """)!.AsObject();

        var outDoc = PathPrefixPlainTextLinkify.Apply(doc, Rules);
        var href = outDoc.ToJsonString();
        Assert.Contains("link", href, StringComparison.Ordinal);
        Assert.Contains("jira.viannacloud.ir/browse/LMS-1", href, StringComparison.Ordinal);
    }
}