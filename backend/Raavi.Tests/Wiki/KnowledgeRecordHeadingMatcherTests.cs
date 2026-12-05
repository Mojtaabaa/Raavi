using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Tests.Wiki;

public sealed class KnowledgeRecordHeadingMatcherTests
{
    [Fact]
    public void Decision_template_sections_infer_Decision_kind()
    {
        var doc = BuildDoc(KnowledgeRecordHeadingMatcher.DecisionHeadings);
        Assert.Equal(KnowledgeRecordKinds.Decision, KnowledgeRecordHeadingMatcher.InferKind(doc));
    }

    [Fact]
    public void Incident_template_sections_infer_Incident_kind()
    {
        var doc = BuildDoc(KnowledgeRecordHeadingMatcher.IncidentHeadings);
        Assert.Equal(KnowledgeRecordKinds.Incident, KnowledgeRecordHeadingMatcher.InferKind(doc));
    }

    [Fact]
    public void System_catalog_sections_infer_System_kind()
    {
        var doc = BuildDoc(KnowledgeRecordHeadingMatcher.SystemHeadings);
        Assert.Equal(KnowledgeRecordKinds.System, KnowledgeRecordHeadingMatcher.InferKind(doc));
    }

    [Fact]
    public void Generic_page_does_not_match()
    {
        var doc = BuildDoc("Hello", "World");
        Assert.Null(KnowledgeRecordHeadingMatcher.InferKind(doc));
    }

    private static RaaviDocument BuildDoc(params string[] headings)
    {
        var content = new System.Text.Json.Nodes.JsonArray();
        foreach (var h in headings)
        {
            content.Add(new System.Text.Json.Nodes.JsonObject
            {
                ["type"] = "heading",
                ["attrs"] = new System.Text.Json.Nodes.JsonObject { ["level"] = 2 },
                ["content"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject
                {
                    ["type"] = "text",
                    ["text"] = h,
                }),
            });
            content.Add(new System.Text.Json.Nodes.JsonObject { ["type"] = "paragraph" });
        }

        var root = new System.Text.Json.Nodes.JsonObject
        {
            ["schema"] = RaaviDocument.SchemaName,
            ["schemaVersion"] = 5,
            ["doc"] = new System.Text.Json.Nodes.JsonObject { ["type"] = "doc", ["content"] = content },
        };
        return RaaviDocument.Parse(root.ToJsonString());
    }
}