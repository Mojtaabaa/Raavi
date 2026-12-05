using System.Text;
using System.Text.Json.Nodes;

namespace Raavi.Wiki.Editor;

/// <summary>
/// Turns plain-text path-prefix and matching absolute URLs into link marks (display only; JSON transform before render).</summary>
public static class PathPrefixPlainTextLinkify
{
    private static bool IsPathChar(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '/' or '.' or '_' or '-' or '%' or '?' or '&' or '=';

    public static JsonObject Apply(JsonObject doc, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        if (rules.Count == 0)
        {
            return doc;
        }

        var clone = doc.DeepClone().AsObject();
        if (clone["content"] is JsonArray root)
        {
            WalkBlocks(root, rules);
        }

        return clone;
    }

    private static void WalkBlocks(JsonArray nodes, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        foreach (var node in nodes.OfType<JsonObject>())
        {
            var type = node["type"]?.GetValue<string>();
            if (type is "paragraph" or "heading" or "tableCell" or "tableHeader")
            {
                if (node["content"] is JsonArray inner)
                {
                    WalkInlines(inner, rules);
                    WalkBlocks(inner, rules);
                }
            }
            else if (node["content"] is JsonArray inner)
            {
                WalkBlocks(inner, rules);
            }
        }
    }

    private static void WalkInlines(JsonArray inlines, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        for (var i = 0; i < inlines.Count; i++)
        {
            if (inlines[i] is not JsonObject t || t["type"]?.GetValue<string>() != "text")
            {
                continue;
            }

            if (HasLinkMark(t))
            {
                continue;
            }

            var text = t["text"]?.GetValue<string>();
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            var splits = SplitPlainText(text, rules);
            if (splits.Count <= 1 && splits[0].Href is null)
            {
                continue;
            }

            var marks = t["marks"] as JsonArray;
            var replacement = new JsonArray();
            foreach (var part in splits)
            {
                if (part.Text.Length == 0)
                {
                    continue;
                }

                if (part.Href is { } href)
                {
                    var linkMarks = CloneMarks(marks);
                    linkMarks.Add(new JsonObject { ["type"] = "link", ["attrs"] = new JsonObject { ["href"] = href } });
                    replacement.Add(new JsonObject { ["type"] = "text", ["text"] = part.Text, ["marks"] = linkMarks });
                }
                else
                {
                    var plain = new JsonObject { ["type"] = "text", ["text"] = part.Text };
                    if (marks is { Count: > 0 })
                    {
                        plain["marks"] = marks.DeepClone();
                    }

                    replacement.Add(plain);
                }
            }

            inlines.RemoveAt(i);
            var insertAt = i;
            foreach (var n in replacement)
            {
                inlines.Insert(insertAt++, n?.DeepClone());
            }

            i = insertAt - 1;
        }
    }

    private static bool HasLinkMark(JsonObject textNode) =>
        textNode["marks"] is JsonArray marks && marks.Any(m => m is JsonObject o && o["type"]?.GetValue<string>() == "link");

    private static JsonArray CloneMarks(JsonArray? marks)
    {
        var a = marks?.DeepClone().AsArray() ?? new JsonArray();
        return a;
    }

    private sealed record Part(string Text, string? Href);

    private static List<Part> SplitPlainText(string text, IReadOnlyList<LinkPathRewrites.Rule> rules)
    {
        var matches = new List<(int Start, int End, string Href)>();
        CollectUrlMatches(text, rules, matches);
        CollectPathMatches(text, rules, matches);
        if (matches.Count == 0)
        {
            return [new Part(text, null)];
        }

        matches = matches.OrderBy(m => m.Start).ThenByDescending(m => m.End - m.Start).ToList();
        var merged = new List<(int Start, int End, string Href)>();
        foreach (var m in matches)
        {
            if (merged.Any(x => m.Start < x.End && m.End > x.Start))
            {
                continue;
            }

            merged.Add(m);
        }

        merged.Sort((a, b) => a.Start.CompareTo(b.Start));
        var parts = new List<Part>();
        var pos = 0;
        foreach (var (start, end, href) in merged)
        {
            if (start > pos)
            {
                parts.Add(new Part(text[pos..start], null));
            }

            parts.Add(new Part(text[start..end], href));
            pos = end;
        }

        if (pos < text.Length)
        {
            parts.Add(new Part(text[pos..], null));
        }

        return parts;
    }

    private static void CollectUrlMatches(string text, IReadOnlyList<LinkPathRewrites.Rule> rules, List<(int, int, string)> matches)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (!text.AsSpan(i).StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !text.AsSpan(i).StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var j = i;
            while (j < text.Length && !char.IsWhiteSpace(text[j]) && text[j] is not '"' and not '\'' and not ')' and not ']' and not '>' and not '<')
            {
                j++;
            }

            var candidate = text[i..j].TrimEnd('.', ',', ';', ':');
            var trimLen = text[i..j].Length - candidate.Length;
            j -= trimLen;
            if (LinkPathRewrites.TryRewrite(rules, candidate, out _))
            {
                matches.Add((i, j, candidate));
            }

            i = j;
        }
    }

    private static void CollectPathMatches(string text, IReadOnlyList<LinkPathRewrites.Rule> rules, List<(int, int, string)> matches)
    {
        foreach (var rule in rules)
        {
            if (rule.Prefix.Length == 0)
            {
                continue;
            }

            for (var i = 0; i <= text.Length - rule.Prefix.Length; i++)
            {
                if (!text.AsSpan(i).StartsWith(rule.Prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (i > 0 && (char.IsAsciiLetterOrDigit(text[i - 1]) || text[i - 1] is '/' or '_' or '-'))
                {
                    continue;
                }

                var end = i + rule.Prefix.Length;
                if (end >= text.Length || text[end] != '/')
                {
                    continue;
                }

                while (end < text.Length && IsPathChar(text[end]))
                {
                    end++;
                }

                var candidate = text[i..end];
                if (LinkPathRewrites.TryRewrite(rules, candidate, out _))
                {
                    matches.Add((i, end, candidate));
                }
            }
        }
    }
}