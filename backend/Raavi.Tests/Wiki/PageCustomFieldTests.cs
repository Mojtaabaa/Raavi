using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>EKOS P2.03: space page field schema and per-page values.</summary>
[Collection(SqlTestGroup.Name)]
public sealed class PageCustomFieldTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Space_admin_can_define_schema_and_editors_set_page_values()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Metadata page")).GetProperty("id").GetGuid();

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var putSchema = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new object[]
            {
                new { name = "Risk level", type = "Select", options = new[] { new { label = "Low" }, new { label = "High" } } },
                new { name = "Due", type = "Date" },
            },
        }, withXsrf: true, ifMatch: schemaEtag);
        var schema = await ReadAsync(putSchema);
        Assert.Equal(1, schema.GetProperty("revision").GetInt32());
        var riskId = schema.GetProperty("fields").EnumerateArray().First(f => f.GetProperty("name").GetString() == "Risk level").GetProperty("id").GetString()!;
        var optionHigh = schema.GetProperty("fields").EnumerateArray().First().GetProperty("options").EnumerateArray().Last().GetProperty("id").GetString()!;
        var dueId = schema.GetProperty("fields").EnumerateArray().First(f => f.GetProperty("name").GetString() == "Due").GetProperty("id").GetString()!;

        var (_, valuesEtag) = await GetWithETagAsync(member, $"api/v1/content/{pageId}/custom-fields");
        using var putValues = await member.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/custom-fields", new
        {
            values = new Dictionary<string, object> { [riskId] = optionHigh, [dueId] = "2026-12-10" },
        }, withXsrf: true, ifMatch: valuesEtag);
        Assert.Equal(HttpStatusCode.OK, putValues.StatusCode);
        var values = await member.GetJsonAsync($"api/v1/content/{pageId}/custom-fields");
        Assert.Equal(optionHigh, values.GetProperty("values").GetProperty(riskId).GetString());
    }

    [Fact]
    public async Task Member_cannot_update_space_field_schema()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var denied = await member.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new[] { new { name = "Owner", type = "Text" } },
        }, withXsrf: true, ifMatch: schemaEtag);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task Publish_blocked_until_required_custom_fields_are_filled()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Gate page")).GetProperty("id").GetGuid();

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var putSchema = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new[] { new { name = "Owner", type = "Text", required = true } },
        }, withXsrf: true, ifMatch: schemaEtag);
        await ReadAsync(putSchema);

        var (_, draftEtag) = await GetWithETagAsync(member, $"api/v1/content/{pageId}/draft");
        using (await member.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/draft", new
        {
            title = "Gate page",
            body = new { schema = "raavi.doc", schemaVersion = 2, doc = new { type = "doc", content = new[] { new { type = "paragraph", content = new[] { new { type = "text", text = "Body" } } } } } },
        }, withXsrf: true, ifMatch: draftEtag)) { }

        (_, draftEtag) = await GetWithETagAsync(member, $"api/v1/content/{pageId}/draft");
        using var blocked = await member.SendAsync(HttpMethod.Post, $"api/v1/content/{pageId}/publish", new { changeSummary = (string?)null, publishAt = (DateTimeOffset?)null }, withXsrf: true, ifMatch: draftEtag);
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Contains("page_fields.required_missing", await blocked.Content.ReadAsStringAsync());

        var ownerId = (await admin.GetJsonAsync($"api/v1/spaces/{key}/page-fields")).GetProperty("fields")[0].GetProperty("id").GetString()!;
        var (_, valuesEtag) = await GetWithETagAsync(member, $"api/v1/content/{pageId}/custom-fields");
        using (await member.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/custom-fields", new { values = new Dictionary<string, string> { [ownerId] = "Ops" } }, withXsrf: true, ifMatch: valuesEtag)) { }

        (_, draftEtag) = await GetWithETagAsync(member, $"api/v1/content/{pageId}/draft");
        using var ok = await member.SendAsync(HttpMethod.Post, $"api/v1/content/{pageId}/publish", new { changeSummary = (string?)null, publishAt = (DateTimeOffset?)null }, withXsrf: true, ifMatch: draftEtag);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task Search_filters_pages_by_custom_field_value()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var matchId = (await CreatePageAsync(admin, key, "Alpha doc")).GetProperty("id").GetGuid();
        var otherId = (await CreatePageAsync(admin, key, "Beta doc")).GetProperty("id").GetGuid();

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        var schema = await ReadAsync(await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new[] { new { name = "Tier", type = "Select", options = new[] { new { label = "Gold" }, new { label = "Silver" } } } },
        }, withXsrf: true, ifMatch: schemaEtag));
        var tierId = schema.GetProperty("fields")[0].GetProperty("id").GetString()!;
        var gold = schema.GetProperty("fields")[0].GetProperty("options")[0].GetProperty("id").GetString()!;

        async Task SetTier(Guid pageId, string optionId)
        {
            var (_, tag) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}/custom-fields");
            using (await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/custom-fields", new { values = new Dictionary<string, string> { [tierId] = optionId } }, withXsrf: true, ifMatch: tag)) { }
        }

        await SetTier(matchId, gold);
        await SetTier(otherId, schema.GetProperty("fields")[0].GetProperty("options")[1].GetProperty("id").GetString()!);

        var search = await admin.GetJsonAsync($"api/v1/search?spaces={key}&cf={tierId}:{gold}");
        var ids = search.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("contentId").GetGuid()).ToHashSet();
        Assert.Contains(matchId, ids);
        Assert.DoesNotContain(otherId, ids);
    }
}