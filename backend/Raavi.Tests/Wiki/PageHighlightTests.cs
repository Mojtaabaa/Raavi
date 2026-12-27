using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Tenancy.Application;
using Raavi.Domain.Common;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class PageHighlightTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static TenantDto ToTenantDto(IdentityTestKit.TestTenant tenant) =>
        new(tenant.Id, tenant.Code, tenant.Slug, "آزمون", "Test", TenantStatus.Active, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, null);

    [Fact]
    public async Task Member_can_store_highlights_on_draft_page()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Draft hl", body: DocV1("highlight me"))).GetProperty("id").GetGuid();

        var putBody = new
        {
            items = new[]
            {
                new
                {
                    id = Guid.NewGuid(),
                    color = "amber",
                    exact = "highlight",
                    prefix = "",
                    suffix = " me",
                    savedAtVersionId = (Guid?)null,
                    createdAt = DateTimeOffset.UtcNow,
                },
            },
        };
        using var put = await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/highlights", putBody, withXsrf: true);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var got = await admin.GetJsonAsync($"api/v1/content/{pageId}/highlights");
        Assert.Equal(1, got.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Guest_cookie_stores_highlights_on_public_page()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var created = await CreatePageAsync(admin, key, "Public hl", body: DocV1("guest highlight"));
        var pageId = created.GetProperty("id").GetGuid();
        var slug = created.GetProperty("slug").GetString()!;
        await SeedPublicPageOnlyAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        using var put = await guest.SendAsync(
            HttpMethod.Put,
            $"api/v1/public/docs/spaces/{key}/pages/{slug}/highlights",
            new
            {
                items = new[]
                {
                    new
                    {
                        id = Guid.NewGuid(),
                        color = "sky",
                        exact = "guest",
                        prefix = "",
                        suffix = " highlight",
                        savedAtVersionId = (Guid?)null,
                        createdAt = DateTimeOffset.UtcNow,
                    },
                },
            },
            withXsrf: false);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var get = await guest.GetAsync($"api/v1/public/docs/spaces/{key}/pages/{slug}/highlights");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Login_merges_guest_highlights_into_member_account()
    {
        var (tenant, adminBrowser, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(adminBrowser)).GetProperty("key").GetString()!;
        var spaceId = (await adminBrowser.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var created = await CreatePageAsync(adminBrowser, key, "Merge hl", body: DocV1("merge guest text"));
        var pageId = created.GetProperty("id").GetGuid();
        var slug = created.GetProperty("slug").GetString()!;
        await SeedPublicPageOnlyAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(adminBrowser));

        var highlightId = Guid.NewGuid();
        using var guest = new Browser(fx.Api, tenant.Host);
        await guest.PrimeAsync();
        using (var put = await guest.SendAsync(
            HttpMethod.Put,
            $"api/v1/public/docs/spaces/{key}/pages/{slug}/highlights",
            new
            {
                items = new[]
                {
                    new
                    {
                        id = highlightId,
                        color = "mint",
                        exact = "guest",
                        prefix = "merge ",
                        suffix = " text",
                        savedAtVersionId = (Guid?)null,
                        createdAt = DateTimeOffset.UtcNow,
                    },
                },
            },
            withXsrf: false))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        var adminEmail = (await adminBrowser.GetJsonAsync("api/v1/auth/me")).GetProperty("email").GetString()!;
        await guest.PostOkAsync("api/v1/auth/login/local", new { email = adminEmail, password = IdentityTestKit.Password });
        var merged = await guest.PostOkAsync("api/v1/me/highlights/merge-guest");
        Assert.Equal(1, merged.GetProperty("highlightsAdded").GetInt32());

        var memberHighlights = await guest.GetJsonAsync($"api/v1/content/{pageId}/highlights");
        Assert.Equal(1, memberHighlights.GetProperty("items").GetArrayLength());
        Assert.Equal(highlightId, memberHighlights.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    private static async Task SeedPublicPageOnlyAsync(SqlServerFixture fx, IdentityTestKit.TestTenant tenant, Guid spaceId, Guid pageId, Guid adminId)
    {
        await using var scope = fx.TenantScope(ToTenantDto(tenant));
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var now = DateTimeOffset.UtcNow;
        var settings = await db.PagePublicSettings.FirstOrDefaultAsync(p => p.Id == pageId);
        if (settings is null)
        {
            settings = PagePublicSettings.Create(tenant.Id, pageId, spaceId);
            db.PagePublicSettings.Add(settings);
        }

        settings.Publish(adminId, now, new PagePublicSeoValues(true, null, null, null, null, false));
        await db.SaveChangesAsync();
    }

    private static object DocV1(params string[] paragraphs) => new
    {
        schema = "raavi.doc",
        schemaVersion = 1,
        doc = new { type = "doc", content = paragraphs.Select(p => new { type = "paragraph", content = new[] { new { type = "text", text = p } } }).ToArray() },
    };

    private static async Task<Guid> AdminIdAsync(Browser admin) => (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
}