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
}