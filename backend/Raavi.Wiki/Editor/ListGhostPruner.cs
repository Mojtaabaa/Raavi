using System.Text.Json.Nodes;

namespace Raavi.Wiki.Editor;

/// <summary>Removes Confluence-style spacer list items and collapses leading empty paragraphs inside real items.</summary>
public static class ListGhostPruner
{
    public static void Prune(JsonObject doc)
    {
        if (doc["content"] is JsonArray root)
        {
            Walk(root);
            RemoveEmptyLists(root);
        }
    }

    private static void Walk(JsonArray nodes)
    {
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            if (nodes[i] is not JsonObject node)
            {
                continue;
            }

            if (node["content"] is JsonArray inner)
            {
                Walk(inner);
                var type = node["type"]?.GetValue<string>();
                if (type is "bulletList" or "orderedList")
                {
                    HoistWrapperItems(inner);
                    PruneGhostItems(inner);
                }
                else if (type == "listItem")
                {
                    StripLeadingEmptyParagraphs(inner);
                }
            }
        }
    }

    private static void PruneGhostItems(JsonArray items)
    {
        for (var i = items.Count - 1; i >= 0; i--)
        {
            if (items[i] is JsonObject item && IsGhostOnlyListItem(item))
            {
                items.RemoveAt(i);
            }
        }
    }

    private static bool IsGhostOnlyListItem(JsonObject item)
    {
        if (item["content"] is not JsonArray content || content.Count == 0)
        {
            return true;
        }

        if (content.Any(n => n is JsonObject o && o["type"]?.GetValue<string>() is "bulletList" or "orderedList"))
        {
            return false;
        }

        return content.All(n => n is JsonObject o && o["type"]?.GetValue<string>() == "paragraph" && IsEmptyParagraph(o));
    }

    private static void StripLeadingEmptyParagraphs(JsonArray content)
    {
        // Never strip the lone empty paragraph before a nested list — listItem schema requires a leading paragraph.
        while (content.Count >= 2 && content[0] is JsonObject p && content[1] is JsonObject q && IsEmptyParagraph(p) && IsEmptyParagraph(q))
        {
            content.RemoveAt(0);
        }
    }

    /// <summary>Confluence depth uses wrapper items (empty paragraph + single nested list); hoist their children to drop ghost markers.</summary>
    private static void HoistWrapperItems(JsonArray items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] is not JsonObject item || item["content"] is not JsonArray content || !IsWrapperOnlyListItem(content))
            {
                continue;
            }

            var nested = content.OfType<JsonObject>().First(IsListType);
            if (nested["content"] is not JsonArray nestedItems || nestedItems.Count == 0)
            {
                continue;
            }

            items.RemoveAt(i);
            for (var j = nestedItems.Count - 1; j >= 0; j--)
            {
                items.Insert(i, nestedItems[j]!.DeepClone());
            }

            i--;
        }
    }

    private static bool IsWrapperOnlyListItem(JsonArray content)
    {
        JsonObject? nestedList = null;
        foreach (var node in content)
        {
            if (node is not JsonObject block)
            {
                return false;
            }

            var type = block["type"]?.GetValue<string>();
            if (type is "bulletList" or "orderedList")
            {
                if (nestedList is not null)
                {
                    return false;
                }

                nestedList = block;
                continue;
            }

            if (type != "paragraph" || !IsEmptyParagraph(block))
            {
                return false;
            }
        }

        return nestedList is not null;
    }

    private static bool IsListType(JsonObject node) =>
        node["type"]?.GetValue<string>() is "bulletList" or "orderedList";

    private static void RemoveEmptyLists(JsonArray nodes)
    {
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            if (nodes[i] is not JsonObject node)
            {
                continue;
            }

            if (node["content"] is JsonArray inner)
            {
                RemoveEmptyLists(inner);
            }

            if (node["type"]?.GetValue<string>() is "bulletList" or "orderedList"
                && node["content"] is JsonArray items
                && items.Count == 0)
            {
                nodes.RemoveAt(i);
            }
        }
    }

    public static bool IsEmptyParagraph(JsonNode? node)
    {
        if ((string?)node?["type"] != "paragraph")
        {
            return false;
        }

        if (node["content"] is not JsonArray c || c.Count == 0)
        {
            return true;
        }

        foreach (var child in c)
        {
            if (child is not JsonObject inline)
            {
                return false;
            }

            var type = inline["type"]?.GetValue<string>();
            if (type == "hardBreak")
            {
                continue;
            }

            if (type == "text")
            {
                var text = inline["text"]?.GetValue<string>() ?? string.Empty;
                if (IsInvisibleText(text))
                {
                    continue;
                }

                return false;
            }

            return false;
        }

        return true;
    }

    private static bool IsInvisibleText(string text) =>
        string.IsNullOrWhiteSpace(text.Replace('\u00a0', ' ').Replace('\u200b', ' ').Replace('\ufeff', ' '));
}