using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>EKOS B2: knowledge relationship edges (SQL), ACL on both ends, Manual-only delete.</summary>
[Collection(SqlTestGroup.Name)]
public sealed class KnowledgeRelationshipTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Manual_content_links_create_list_and_remove_without_deleting_pages()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin);
        var key = space.GetProperty("key").GetString()!;
        var a = await CreatePageAsync(admin, key, "Decision A");
        var b = await CreatePageAsync(admin, key, "Incident B");
        var aId = Id(a);
        var bId = Id(b);

        using (var created = await admin.PostAsync($"api/v1/content/{aId}/relationships", new { relationshipType = "References", targetContentId = bId }))
        {
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var body = await ReadAsync(created);
            Assert.Equal("References", body.GetProperty("relationshipType").GetString());
            Assert.Equal("Outgoing", body.GetProperty("direction").GetString());
            Assert.True(body.GetProperty("canRemove").GetBoolean());
        }

        using (var dup = await admin.PostAsync($"api/v1/content/{aId}/relationships", new { relationshipType = "References", targetContentId = bId }))
        {
            await Browser.AssertStatusAsync(dup, HttpStatusCode.Conflict, "relationship.duplicate");
        }

        var fromA = await admin.GetJsonAsync($"api/v1/content/{aId}/relationships");
        Assert.Contains(fromA.EnumerateArray(), r => r.GetProperty("targetContentId").GetGuid() == bId);

        var fromB = await admin.GetJsonAsync($"api/v1/content/{bId}/relationships");
        Assert.Contains(fromB.EnumerateArray(), r => r.GetProperty("direction").GetString() == "Incoming");

        var relId = fromA.EnumerateArray().First(r => r.GetProperty("targetContentId").GetGuid() == bId).GetProperty("id").GetGuid();
        using (var del = await admin.DeleteAsync($"api/v1/content/{aId}/relationships/{relId}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
        }

        Assert.Empty((await admin.GetJsonAsync($"api/v1/content/{aId}/relationships")).EnumerateArray());
        Assert.Equal("Incident B", (await admin.GetJsonAsync($"api/v1/content/{bId}")).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Invisible_target_cannot_be_linked_and_self_link_is_rejected()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var open = await CreateSpaceAsync(admin, visibility: "Open");
        var secret = await CreateSpaceAsync(admin, visibility: "Private", name: "Secret");
        var openPage = await CreatePageAsync(member, open.GetProperty("key").GetString()!, "Open notes");
        var secretPage = await CreatePageAsync(admin, secret.GetProperty("key").GetString()!, "Secret notes");
        var openId = Id(openPage);
        var secretId = Id(secretPage);

        using (var denied = await member.PostAsync($"api/v1/content/{openId}/relationships", new { relationshipType = "RelatedTo", targetContentId = secretId }))
        {
            await Browser.AssertStatusAsync(denied, HttpStatusCode.NotFound);
        }

        using (var self = await admin.PostAsync($"api/v1/content/{openId}/relationships", new { relationshipType = "RelatedTo", targetContentId = openId }))
        {
            await Browser.AssertStatusAsync(self, HttpStatusCode.BadRequest, "relationship.self");
        }
    }

    [Fact]
    public async Task Graph_neighborhood_respects_view_permissions_and_depth()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var open = await CreateSpaceAsync(admin, visibility: "Open");
        var secret = await CreateSpaceAsync(admin, visibility: "Private", name: "GraphSecret");
        var openKey = open.GetProperty("key").GetString()!;
        var secretKey = secret.GetProperty("key").GetString()!;
        var a = await CreatePageAsync(admin, openKey, "Graph A");
        var b = await CreatePageAsync(admin, openKey, "Graph B");
        var c = await CreatePageAsync(admin, openKey, "Graph C");
        var hidden = await CreatePageAsync(admin, secretKey, "Hidden D");
        var aId = Id(a);
        var bId = Id(b);
        var cId = Id(c);
        var hiddenId = Id(hidden);

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsync($"api/v1/content/{aId}/relationships", new { relationshipType = "References", targetContentId = bId })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsync($"api/v1/content/{bId}/relationships", new { relationshipType = "DependsOn", targetContentId = cId })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsync($"api/v1/content/{cId}/relationships", new { relationshipType = "RelatedTo", targetContentId = hiddenId })).StatusCode);

        var adminGraph = await admin.GetJsonAsync($"api/v1/content/{aId}/graph?depth=3");
        var adminNodeIds = new HashSet<Guid>();
        foreach (var node in adminGraph.GetProperty("nodes").EnumerateArray())
        {
            if (node.TryGetProperty("contentId", out var cid) && cid.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                adminNodeIds.Add(cid.GetGuid());
            }
        }
        Assert.Contains(aId, adminNodeIds);
        Assert.Contains(bId, adminNodeIds);
        Assert.Contains(cId, adminNodeIds);
        Assert.Contains(hiddenId, adminNodeIds);
        Assert.True(adminGraph.GetProperty("edges").EnumerateArray().Any());

        var memberGraph = await member.GetJsonAsync($"api/v1/content/{aId}/graph?depth=3");
        var memberNodeIds = new HashSet<Guid>();
        foreach (var node in memberGraph.GetProperty("nodes").EnumerateArray())
        {
            if (node.TryGetProperty("contentId", out var cid) && cid.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                memberNodeIds.Add(cid.GetGuid());
            }
        }
        Assert.Contains(aId, memberNodeIds);
        Assert.Contains(bId, memberNodeIds);
        Assert.Contains(cId, memberNodeIds);
        Assert.DoesNotContain(hiddenId, memberNodeIds);
        Assert.DoesNotContain(
            memberGraph.GetProperty("edges").EnumerateArray(),
            e => e.GetProperty("targetNodeKey").GetString() == hiddenId.ToString("D"));
    }

    [Fact]
    public async Task Labels_project_to_tagged_with_edges_and_drop_on_remove()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var space = await CreateSpaceAsync(admin);
        var key = space.GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Runbook");
        var pageId = Id(page);

        using (var add = await admin.PostAsync($"api/v1/content/{pageId}/labels", new { name = "ops-runbook" }))
        {
            Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        }

        var rel = await admin.GetJsonAsync($"api/v1/content/{pageId}/relationships");
        var tagged = rel.EnumerateArray().Single(r =>
            r.GetProperty("relationshipType").GetString() == "TaggedWith"
            && r.GetProperty("targetKind").GetString() == "Label");
        Assert.Equal("ops-runbook", tagged.GetProperty("targetExternalKey").GetString());
        Assert.False(tagged.GetProperty("canRemove").GetBoolean());

        using (var rem = await admin.DeleteAsync($"api/v1/content/{pageId}/labels/ops-runbook"))
        {
            Assert.Equal(HttpStatusCode.OK, rem.StatusCode);
        }

        var after = await admin.GetJsonAsync($"api/v1/content/{pageId}/relationships");
        Assert.DoesNotContain(after.EnumerateArray(), r => r.GetProperty("relationshipType").GetString() == "TaggedWith");
    }
}
