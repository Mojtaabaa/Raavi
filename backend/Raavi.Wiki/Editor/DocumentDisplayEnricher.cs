using System.Text.Json.Nodes;

namespace Raavi.Wiki.Editor;

/// <summary>Display-only transforms for page bodies returned by the API (storage in SQL is unchanged).</summary>
public static class DocumentDisplayEnricher
{
    public static JsonObject Enrich(JsonObject doc, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        if (rules.Count == 0)
        {
            return doc;
        }

        var clone = doc.DeepClone().AsObject();
        var linked = PathPrefixPlainTextLinkify.Apply(clone, rules);
        RewriteLinkHrefs(linked, rules);
        return linked;
    }

    private static void RewriteLinkHrefs(JsonObject doc, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        if (doc["content"] is JsonArray root)
        {
            WalkBlocks(root, rules);
        }
    }

    private static void WalkBlocks(JsonArray nodes, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        foreach (var node in nodes.OfType<JsonObject>())
        {
            if (node["content"] is JsonArray inner)
            {
                WalkInlines(inner, rules);
                WalkBlocks(inner, rules);
            }
        }
    }

    private static void WalkInlines(JsonArray inlines, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        foreach (var t in inlines.OfType<JsonObject>())
        {
            if (t["type"]?.GetValue<string>() != "text" || t["marks"] is not JsonArray marks)
            {
                continue;
            }

            foreach (var m in marks.OfType<JsonObject>())
            {
                if (m["type"]?.GetValue<string>() != "link" || m["attrs"] is not JsonObject attrs)
                {
                    continue;
                }

                var href = attrs["href"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(href))
                {
                    continue;
                }

                if (LinkPathRewrites.TryRewrite(rules, href, out var absolute))
                {
                    attrs["href"] = absolute;
                }
            }
        }
    }
}