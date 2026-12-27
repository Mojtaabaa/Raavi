using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>ADR-012 MVP: nested groups, content grants, share links, ACL revision bump.</summary>
[Collection(SqlTestGroup.Name)]
public sealed class Adr012MvpTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Nested_group_inherits_parent_grants()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var parent = Id(await admin.PostOkAsync("api/v1/tenant/groups", new { name = "Parent", description = "" }));
        var child = Id(await admin.PostOkAsync("api/v1/tenant/groups", new { name = "Child", description = "", parentGroupId = parent }));
        await admin.PostOkAsync($"api/v1/tenant/groups/{child}/members/{memberId}");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = Id(await CreatePageAsync(admin, key, "Nested group test"));
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        using (var restrict = await admin.PutAsync($"api/v1/content/{page}/restrictions", new
        {
            view = new object[] { new { subjectType = "Group", subjectId = parent }, new { subjectType = "User", subjectId = adminId } },
            edit = Array.Empty<object>(),
        }))
        {
            await ReadAsync(restrict);
        }

        Assert.Equal("Nested group test", (await member.GetJsonAsync($"api/v1/content/{page}")).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Content_grant_can_allow_edit_when_listed_for_user()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = Id(await CreatePageAsync(admin, key, "Grant override"));
        using (var grants = await admin.PutAsync($"api/v1/content/{page}/grants", new
        {
            grants = new[]
            {
                new { subjectType = "User", subjectId = memberId, action = "Edit", effect = "Allow" },
            },
        }))
        {
            await ReadAsync(grants);
        }

        var rights = (await member.GetJsonAsync($"api/v1/content/{page}")).GetProperty("rights");
        Assert.True(rights.GetProperty("canEdit").GetBoolean());
    }

    [Fact]
    public async Task Share_link_serves_published_page_anonymously_and_revokes_on_restriction_change()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = Id(await CreatePageAsync(admin, key, "Shared page"));
        var expires = DateTimeOffset.UtcNow.AddDays(7);
        var created = await admin.PostOkAsync($"api/v1/content/{page}/share-links", new { expiresAt = expires, allowComment = false });
        var token = created.GetProperty("token").GetString()!;

        using var guest = new Browser(fx.Api, tenant.Host);
        var shared = await guest.GetJsonAsync($"api/v1/share/{token}");
        Assert.Equal("Shared page", shared.GetProperty("title").GetString());

        using (var chg = await admin.PutAsync($"api/v1/content/{page}/restrictions", new
        {
            view = Array.Empty<object>(),
            edit = Array.Empty<object>(),
        }))
        {
            await ReadAsync(chg);
        }
        using var gone = await guest.GetAsync($"api/v1/share/{token}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Group_change_bumps_acl_revision_in_host_context()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var before = (await admin.GetJsonAsync("api/v1/host/context")).GetProperty("tenant").GetProperty("aclRevision").GetInt64();
        var group = Id(await admin.PostOkAsync("api/v1/tenant/groups", new { name = $"Acl-{Guid.NewGuid():N}"[..12], description = "" }));
        var after = (await admin.GetJsonAsync("api/v1/host/context")).GetProperty("tenant").GetProperty("aclRevision").GetInt64();
        Assert.True(after > before);
        await admin.DeleteAsync($"api/v1/tenant/groups/{group}");
    }
}