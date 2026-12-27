using System.Net;
using System.Net.Http.Headers;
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
public sealed class PublicDocumentationTests(SqlServerFixture fx)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly WikiTestKit _kit = new(fx);

    private static object DocV1(params string[] paragraphs) => new
    {
        schema = "raavi.doc",
        schemaVersion = 1,
        doc = new { type = "doc", content = paragraphs.Select(p => new { type = "paragraph", content = new[] { new { type = "text", text = p } } }).ToArray() },
    };

    private static async Task<Guid> AdminIdAsync(Browser admin) => (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();

    private static TenantDto ToTenantDto(IdentityTestKit.TestTenant tenant) =>
        new(tenant.Id, tenant.Code, tenant.Slug, "آزمون", "Test", TenantStatus.Active, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, null);

    private static async Task SeedPublicAsync(SqlServerFixture fx, IdentityTestKit.TestTenant tenant, Guid spaceId, Guid pageId, Guid adminId, bool isPublic = true)
    {
        await using var scope = fx.TenantScope(ToTenantDto(tenant));
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var now = DateTimeOffset.UtcNow;
        if (!await db.SpacePublicPortals.AnyAsync(p => p.Id == spaceId))
        {
            var portal = SpacePublicPortal.Create(tenant.Id, spaceId, adminId, now);
            portal.Apply(true, null, null, "fa", null, true, true, true, true, false, null, null, null, adminId, now);
            db.SpacePublicPortals.Add(portal);
        }

        var settings = await db.PagePublicSettings.FirstOrDefaultAsync(p => p.Id == pageId);
        if (settings is null)
        {
            settings = PagePublicSettings.Create(tenant.Id, pageId, spaceId);
            db.PagePublicSettings.Add(settings);
        }

        if (isPublic)
        {
            settings.Publish(adminId, now, new PagePublicSeoValues(true, null, null, null, null, false));
        }
        else
        {
            settings.Unpublish(adminId, now);
        }

        await db.SaveChangesAsync();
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

    [Fact]
    public async Task Anonymous_can_read_public_page_without_portal_when_simple_public_pages()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Open note", body: DocV1("hello public"))).GetProperty("id").GetGuid();
        await SeedPublicPageOnlyAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        var body = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/open-note");
        Assert.Equal("Open note", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Anonymous_can_read_explicitly_published_pages_only()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Install guide", body: DocV1("published body"))).GetProperty("id").GetGuid();

        using var guest = new Browser(fx.Api, tenant.Host);
        using (var blocked = await guest.GetAsync($"api/v1/public/docs/spaces/{key}/pages/install-guide"))
        {
            Assert.Equal(HttpStatusCode.NotFound, blocked.StatusCode);
        }

        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        var body = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/install-guide");
        Assert.Equal("Install guide", body.GetProperty("title").GetString());
        Assert.Equal("published body", body.GetProperty("body").GetProperty("doc").GetProperty("content")[0].GetProperty("content")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task Draft_edits_do_not_change_anonymous_body_until_wiki_publish()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Guide", body: DocV1("v1"))).GetProperty("id").GetGuid();
        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        await EditDraftAsync(admin, pageId, "Guide", "draft-only");

        var body = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/guide");
        Assert.Equal("v1", body.GetProperty("body").GetProperty("doc").GetProperty("content")[0].GetProperty("content")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task Unpublish_revokes_anonymous_access_immediately()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Temp", body: DocV1("x"))).GetProperty("id").GetGuid();
        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"api/v1/public/docs/spaces/{key}/pages/temp")).StatusCode);

        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin), isPublic: false);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"api/v1/public/docs/spaces/{key}/pages/temp")).StatusCode);
    }

    [Fact]
    public async Task Private_child_of_public_parent_stays_hidden()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var parent = await CreatePageAsync(admin, key, "Parent", body: DocV1("p"));
        var parentId = parent.GetProperty("id").GetGuid();
        var parentSlug = parent.GetProperty("slug").GetString()!;
        var child = await CreatePageAsync(admin, key, "Child private", parentId: parentId, body: DocV1("c"));
        var childSlug = child.GetProperty("slug").GetString()!;
        await SeedPublicAsync(fx, tenant, spaceId, parentId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"api/v1/public/docs/spaces/{key}/pages/{childSlug}")).StatusCode);

        var nav = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/navigation");
        Assert.Single(nav.EnumerateArray());
        Assert.Equal(parentSlug, nav[0].GetProperty("slug").GetString());
        Assert.Empty(nav[0].GetProperty("children").EnumerateArray());
    }

    private static async Task EditDraftAsync(Browser b, Guid id, string title, params string[] text)
    {
        using var draft = await b.GetAsync($"api/v1/content/{id}/draft");
        draft.EnsureSuccessStatusCode();
        var etag = draft.Headers.ETag!.Tag;
        using var save = await b.SendAsync(HttpMethod.Put, $"api/v1/content/{id}/draft", new { title, body = DocV1(text) }, withXsrf: true, ifMatch: etag);
        await ReadAsync(save);
    }

    private static object DocWithImage(Guid attachmentId) => new
    {
        schema = "raavi.doc",
        schemaVersion = 5,
        doc = new
        {
            type = "doc",
            content = new[]
            {
                new
                {
                    type = "image",
                    attrs = new { attachmentId = attachmentId.ToString("D"), alt = (string?)null, width = (int?)null },
                },
            },
        },
    };

    private static async Task<(HttpStatusCode Status, JsonElement Body)> UploadAsync(Browser browser, Guid contentId, byte[] data, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        form.Add(file, "file", fileName);
        using var response = await browser.SendAsync(HttpMethod.Post, $"api/v1/content/{contentId}/attachments", form, withXsrf: true);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    [Fact]
    public async Task Public_attachment_token_streams_when_referenced_on_published_page()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Illustrated", body: DocV1("caption"))).GetProperty("id").GetGuid();
        var uploaded = await UploadAsync(admin, pageId, Png, "tiny.png");
        Assert.Equal(HttpStatusCode.Created, uploaded.Status);
        var imageId = uploaded.Body.GetProperty("id").GetGuid();
        var (_, pageEtag) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}");
        using (var update = await UpdatePageAsync(admin, pageId, pageEtag, "Illustrated", DocWithImage(imageId)))
        {
            await ReadAsync(update);
        }

        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));
        using var guest = new Browser(fx.Api, tenant.Host);
        var page = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/illustrated");
        var token = page.GetProperty("attachmentTokens").GetProperty(imageId.ToString("N")).GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        using var download = await guest.GetAsync($"api/v1/public/docs/attachments/{Uri.EscapeDataString(token!)}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Public_attachment_token_invalid_after_wiki_republish_removes_reference()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Token probe", body: DocV1("x"))).GetProperty("id").GetGuid();
        var uploaded = await UploadAsync(admin, pageId, Png, "a.png");
        var imageId = uploaded.Body.GetProperty("id").GetGuid();
        var (_, etag1) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}");
        using (var update = await UpdatePageAsync(admin, pageId, etag1, "Token probe", DocWithImage(imageId)))
        {
            await ReadAsync(update);
        }

        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));
        using var guest = new Browser(fx.Api, tenant.Host);
        var first = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/token-probe");
        var token = first.GetProperty("attachmentTokens").GetProperty(imageId.ToString("N")).GetString()!;

        var (_, etag2) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}");
        using (var update = await UpdatePageAsync(admin, pageId, etag2, "Token probe", DocV1("no image")))
        {
            await ReadAsync(update);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"api/v1/public/docs/attachments/{Uri.EscapeDataString(token)}")).StatusCode);
    }

    [Fact]
    public async Task Space_administrator_can_enable_portal_and_publish_a_page()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Admin doc", body: DocV1("public soon"))).GetProperty("id").GetGuid();

        using var putPortal = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/public-portal", new
        {
            enabled = true,
            portalTitle = "Help",
            portalDescription = (string?)null,
            defaultLocale = "fa",
            homePageContentId = (Guid?)null,
            showSearch = true,
            showToc = true,
            showBreadcrumbs = true,
            showLastUpdated = true,
            showContributors = false,
            footerMarkdown = (string?)null,
        }, withXsrf: true);
        await ReadAsync(putPortal);

        using var pubSettings = await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/public-settings", new
        {
            isPublic = true,
            allowSearchIndexing = true,
            metaDescription = (string?)null,
        }, withXsrf: true);
        await ReadAsync(pubSettings);

        using var guest = new Browser(fx.Api, tenant.Host);
        var page = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/admin-doc");
        Assert.Equal("Admin doc", page.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Marking_page_public_auto_enables_disabled_portal()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Public auto", body: DocV1("body"))).GetProperty("id").GetGuid();

        using var pubSettings = await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/public-settings", new
        {
            isPublic = true,
            allowSearchIndexing = true,
            metaDescription = (string?)null,
        }, withXsrf: true);
        await ReadAsync(pubSettings);

        var portal = await admin.GetJsonAsync($"api/v1/spaces/{key}/public-portal");
        Assert.False(portal.GetProperty("enabled").GetBoolean());

        using var guest = new Browser(fx.Api, tenant.Host);
        var page = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/pages/public-auto");
        Assert.Equal("Public auto", page.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Public_page_ssr_html_contains_title_and_description()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "SSR doc", body: DocV1("hello ssr world"))).GetProperty("id").GetGuid();
        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        using var response = await guest.GetAsync($"docs/{key}/ssr-doc");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<title>", html, StringComparison.Ordinal);
        Assert.Contains("SSR doc", html, StringComparison.Ordinal);
        Assert.Contains("hello ssr world", html, StringComparison.Ordinal);
        Assert.Contains("application/ld+json", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_page_short_path_ssr_matches_docs_route()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var pageId = (await CreatePageAsync(admin, key, "Short path", body: DocV1("via p"))).GetProperty("id").GetGuid();
        await SeedPublicAsync(fx, tenant, spaceId, pageId, await AdminIdAsync(admin));

        using var guest = new Browser(fx.Api, tenant.Host);
        using var response = await guest.GetAsync($"p/{key}/short-path");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Short path", html, StringComparison.Ordinal);
        Assert.Contains("via p", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Editor_can_save_page_seo_without_publishing()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "SEO target", body: DocV1("body"))).GetProperty("id").GetGuid();

        using var put = await admin.SendAsync(HttpMethod.Put, $"api/v1/content/{pageId}/seo", new
        {
            seoTitle = "Custom SEO title",
            metaDescription = "Short desc",
            canonicalUrl = (string?)null,
            ogImageUrl = (string?)null,
            robotsNoArchive = false,
        }, withXsrf: true);
        await ReadAsync(put);

        var seo = await admin.GetJsonAsync($"api/v1/content/{pageId}/seo");
        Assert.Equal("Custom SEO title", seo.GetProperty("seoTitle").GetString());
        Assert.False(seo.GetProperty("isPublic").GetBoolean());
    }

    [Fact]
    public async Task Page_seo_api_counts_images_missing_alt()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "Alt check", body: DocV1("x"))).GetProperty("id").GetGuid();
        var uploaded = await UploadAsync(admin, pageId, Png, "alt.png");
        Assert.Equal(HttpStatusCode.Created, uploaded.Status);
        var imageId = uploaded.Body.GetProperty("id").GetGuid();
        var (_, pageEtag) = await GetWithETagAsync(admin, $"api/v1/content/{pageId}");
        using (var update = await UpdatePageAsync(admin, pageId, pageEtag, "Alt check", DocWithImage(imageId)))
        {
            await ReadAsync(update);
        }

        var seo = await admin.GetJsonAsync($"api/v1/content/{pageId}/seo");
        Assert.Equal(1, seo.GetProperty("imagesMissingAlt").GetInt32());
    }

    [Fact]
    public async Task Public_search_returns_only_explicitly_public_pages_in_space()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var spaceId = (await admin.GetJsonAsync($"api/v1/spaces/{key}")).GetProperty("id").GetGuid();
        var publicPage = (await CreatePageAsync(admin, key, "Alpha release", body: DocV1("zyxwunique alpha deployment notes"))).GetProperty("id").GetGuid();
        var secretPage = (await CreatePageAsync(admin, key, "Secret zyxwunique", body: DocV1("zyxwunique hidden"))).GetProperty("id").GetGuid();
        await SeedPublicAsync(fx, tenant, spaceId, publicPage, await AdminIdAsync(admin));
        await SeedPublicAsync(fx, tenant, spaceId, secretPage, await AdminIdAsync(admin), isPublic: false);

        using var guest = new Browser(fx.Api, tenant.Host);
        var hits = await guest.GetJsonAsync($"api/v1/public/docs/spaces/{key}/search?q=zyxwunique&limit=10");
        Assert.Equal(1, hits.GetProperty("hits").GetArrayLength());
        Assert.Equal("alpha-release", hits.GetProperty("hits")[0].GetProperty("slug").GetString());
    }
}
