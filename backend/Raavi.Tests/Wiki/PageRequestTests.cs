using System.Net;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>EKOS P3.05: submit page requests through custom field forms.</summary>
[Collection(SqlTestGroup.Name)]
public sealed class PageRequestTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Member_can_submit_request_when_form_enabled()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        var schema = await ReadAsync(await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new[]
            {
                new { name = "Request type", type = "Select", onRequestForm = true, required = true, options = new[] { new { label = "Change" }, new { label = "Incident" } } },
            },
            requestForm = new { enabled = true },
        }, withXsrf: true, ifMatch: schemaEtag));
        var fieldId = schema.GetProperty("fields")[0].GetProperty("id").GetString()!;
        var option = schema.GetProperty("fields")[0].GetProperty("options")[0].GetProperty("id").GetString()!;
        Assert.True(schema.GetProperty("requestForm").GetProperty("canSubmit").GetBoolean());

        using var submit = await member.SendAsync(HttpMethod.Post, $"api/v1/spaces/{key}/page-requests", new
        {
            title = "Access fix",
            values = new Dictionary<string, string> { [fieldId] = option! },
        }, withXsrf: true);
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var body = await ReadAsync(submit);
        var pageId = body.GetProperty("page").GetProperty("id").GetGuid();
        Assert.Equal("Access fix", body.GetProperty("page").GetProperty("title").GetString());

        var values = await member.GetJsonAsync($"api/v1/content/{pageId}/custom-fields");
        Assert.Equal(option, values.GetProperty("values").GetProperty(fieldId).GetString());
    }

    [Fact]
    public async Task Cannot_enable_request_form_without_a_form_field()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var bad = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new[] { new { name = "Internal", type = "Text" } },
            requestForm = new { enabled = true },
        }, withXsrf: true, ifMatch: schemaEtag);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("page_fields.request_form_empty", await bad.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Submit_rejected_when_request_form_disabled()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        using var denied = await member.SendAsync(HttpMethod.Post, $"api/v1/spaces/{key}/page-requests", new { title = "Nope" }, withXsrf: true);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Assert.Contains("page_fields.request_disabled", await denied.Content.ReadAsStringAsync());
    }
}