using System.Text.Json.Nodes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.Application;

/// <summary>Heuristic match of structured system templates by H2 section titles (backfill only).</summary>
public static class KnowledgeRecordHeadingMatcher
{
    private const int MinSectionMatches = 5;

    public static readonly string[] DecisionHeadings =
    [
        "Context", "Problem Statement", "Alternatives", "Final Decision", "Rationale", "Consequences",
        "Decision Owner", "Related Content",
    ];

    public static readonly string[] IncidentHeadings =
    [
        "Summary", "Severity", "Timeline", "Impact", "Root Cause", "Resolution", "Corrective Actions",
        "Preventive Actions", "Lessons Learned", "Related Content",
    ];

    public static readonly string[] SystemHeadings =
    [
        "Overview", "Owners", "APIs", "Dependencies", "Operations", "SLAs", "Related Content",
    ];

    public static string? InferKind(RaaviDocument? body)
    {
        if (body is null)
        {
            return null;
        }

        var h2 = CollectLevel2Headings(body.Doc);
        if (h2.Count == 0)
        {
            return null;
        }

        var decision = DecisionHeadings.Count(h => HeadingPresent(h2, h));
        var incident = IncidentHeadings.Count(h => HeadingPresent(h2, h));
        var system = SystemHeadings.Count(h => HeadingPresent(h2, h));
        if (decision >= MinSectionMatches && decision >= incident && decision >= system)
        {
            return KnowledgeRecordKinds.Decision;
        }

        if (incident >= MinSectionMatches && incident > decision && incident >= system)
        {
            return KnowledgeRecordKinds.Incident;
        }

        const int systemMin = 4;
        if (system >= systemMin && system > decision && system > incident)
        {
            return KnowledgeRecordKinds.System;
        }

        return null;
    }

    private static bool HeadingPresent(HashSet<string> h2, string expected) =>
        h2.Contains(expected) || h2.Any(h => string.Equals(h, expected, StringComparison.OrdinalIgnoreCase));

    private static HashSet<string> CollectLevel2Headings(JsonObject docRoot)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Walk(docRoot, set);
        return set;
    }

    private static void Walk(JsonObject node, HashSet<string> h2)
    {
        if (node["type"]?.GetValue<string>() == "heading")
        {
            var level = (int)(node["attrs"]?["level"]?.GetValue<long>() ?? 1);
            if (level == 2)
            {
                var text = EditorSchema.Current.PlainText(node).Trim();
                if (text.Length > 0)
                {
                    h2.Add(text);
                }
            }
        }

        if (node["content"] is JsonArray children)
        {
            foreach (var c in children.OfType<JsonObject>())
            {
                Walk(c, h2);
            }
        }
    }
}