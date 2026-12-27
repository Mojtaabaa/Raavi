using System.Text.Json.Nodes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;

namespace Raavi.Tests.Wiki;

public sealed class ListGhostPrunerTests
{
    [Fact]
    public void Prune_removes_spacer_list_items_and_keeps_nested_content()
    {
        var doc = JsonNode.Parse("""
            {
              "type": "doc",
              "content": [{
                "type": "bulletList",
                "content": [
                  { "type": "listItem", "content": [{ "type": "paragraph" }] },
                  { "type": "listItem", "content": [{ "type": "paragraph" }] },
                  {
                    "type": "listItem",
                    "content": [
                      { "type": "paragraph" },
                      {
                        "type": "bulletList",
                        "content": [{
                          "type": "listItem",
                          "content": [
                            { "type": "paragraph", "content": [{ "type": "text", "text": "deep" }] }
                          ]
                        }]
                      }
                    ]
                  }
                ]
              }]
            }
            """)!.AsObject();

        ListGhostPruner.Prune(doc);
        var items = doc["content"]![0]!["content"]!.AsArray();
        Assert.Single(items);
        Assert.Contains("deep", doc.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Prune_hoists_wrapper_list_item_with_only_empty_paragraph_before_nested_list()
    {
        var doc = JsonNode.Parse("""
            {
              "type": "doc",
              "content": [{
                "type": "bulletList",
                "content": [{
                  "type": "listItem",
                  "content": [
                    { "type": "paragraph", "content": [{ "type": "hardBreak" }] },
                    {
                      "type": "bulletList",
                      "content": [{
                        "type": "listItem",
                        "content": [{ "type": "paragraph", "content": [{ "type": "text", "text": "nested" }] }]
                      }]
                    }
                  ]
                }]
              }]
            }
            """)!.AsObject();

        ListGhostPruner.Prune(doc);
        var items = doc["content"]![0]!["content"]!.AsArray();
        Assert.Single(items);
        Assert.Equal("nested", items[0]!["content"]![0]!["content"]![0]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void Prune_keeps_leading_empty_paragraph_before_nested_list_for_schema()
    {
        var doc = JsonNode.Parse("""
            {
              "type": "doc",
              "content": [{
                "type": "bulletList",
                "content": [{
                  "type": "listItem",
                  "content": [
                    { "type": "paragraph" },
                    {
                      "type": "bulletList",
                      "content": [{
                        "type": "listItem",
                        "content": [{ "type": "paragraph", "content": [{ "type": "text", "text": "deep" }] }]
                      }]
                    }
                  ]
                }]
              }]
            }
            """)!.AsObject();

        ListGhostPruner.Prune(doc);
        var item = doc["content"]![0]!["content"]![0]!["content"]!.AsArray();
        Assert.Equal("paragraph", item[0]!["type"]!.GetValue<string>());
        Assert.Contains("deep", doc.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_applies_list_ghost_pruning_on_read()
    {
        using var input = System.Text.Json.JsonDocument.Parse("""
            {
              "schema": "raavi.doc",
              "schemaVersion": 3,
              "doc": {
                "type": "doc",
                "content": [{
                  "type": "bulletList",
                  "content": [
                    { "type": "listItem", "content": [{ "type": "paragraph", "content": [{ "type": "text", "text": "\u00a0" }] }] },
                    {
                      "type": "listItem",
                      "content": [{ "type": "paragraph", "content": [{ "type": "text", "text": "visible" }] }]
                    }
                  ]
                }]
              }
            }
            """);

        var parsed = RaaviDocument.Parse(input.RootElement);
        var items = parsed.Doc["content"]![0]!["content"]!.AsArray();
        Assert.Single(items);
        Assert.Contains("visible", parsed.PlainText, StringComparison.Ordinal);
    }
}