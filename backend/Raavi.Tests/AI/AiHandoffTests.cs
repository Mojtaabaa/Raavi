using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Raavi.AI.Handoff;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;

namespace Raavi.Tests.AI;

public sealed class AiHandoffUnitTests
{
    [Fact]
    public void Handoff_url_rules_reject_unsafe_targets()
    {
        Assert.False(HandoffUrlRules.IsSafeBaseUrl("javascript:alert(1)"));
        Assert.False(HandoffUrlRules.IsSafeBaseUrl("//evil.example"));
        Assert.True(HandoffUrlRules.IsSafeBaseUrl("https://chatgpt.com"));
    }

    [Fact]
    public void Installation_defaults_read_from_configuration()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Raavi:Handoff:DefaultProviders:0:Name"] = "chatgpt",
            ["Raavi:Handoff:DefaultProviders:0:DisplayName"] = "ChatGPT",
            ["Raavi:Handoff:DefaultProviders:0:BaseUrl"] = "https://chatgpt.com",
        }).Build();
        var catalog = new HandoffProviderCatalog(null!, cfg, Options.Create(new HandoffOptions()));
        var list = catalog.InstallationDefaults();
        Assert.Single(list);
        Assert.Equal("chatgpt", list[0].Name);
    }
}

[Collection(SqlTestGroup.Name)]
public sealed class AiHandoffApiTests(SqlServerFixture fx)
{
    [Fact]
    public async Task Tenant_admin_can_create_provider_and_member_lists_it()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var created = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "corp-ai",
            displayName = "Corp AI",
            baseUrl = "https://ai.corp.example",
            isEnabled = true,
            isDefault = true,
            openMode = "NewTab",
        });
        var id = created.GetProperty("id").GetGuid();

        using var bad = await admin.PostAsync("api/v1/handoff/admin/providers", new { name = "bad", displayName = "x", baseUrl = "javascript:evil", isEnabled = true, isDefault = false });
        Assert.False(bad.IsSuccessStatusCode);

        var providers = await member.GetJsonAsync("api/v1/handoff/providers");
        Assert.True(providers.ValueKind is JsonValueKind.Array);
        Assert.Contains(providers.EnumerateArray(), p => p.GetProperty("id").GetGuid() == id);

        var hidden = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "hidden-ai",
            displayName = "Hidden",
            baseUrl = "https://hidden.example",
            isEnabled = false,
            isDefault = false,
            openMode = "NewTab",
        });
        var hiddenId = hidden.GetProperty("id").GetGuid();
        var memberList = await member.GetJsonAsync("api/v1/handoff/providers");
        Assert.DoesNotContain(memberList.EnumerateArray(), p => p.GetProperty("id").GetGuid() == hiddenId);

        using var forbidden = await member.PostAsync("api/v1/handoff/admin/providers", new { name = "x", displayName = "x", baseUrl = "https://x.example", isEnabled = true, isDefault = false });
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var put = await member.PutAsync("api/v1/handoff/preferences", new
        {
            preferredProviderId = id,
            lastProviderId = id,
            defaultPrompt = "Summarize",
            confirmBeforeTransfer = true,
        });
        Assert.True(put.IsSuccessStatusCode);
        var prefs = await put.Content.ReadFromJsonAsync<JsonElement>(Browser.Json);
        Assert.Equal("Summarize", prefs.GetProperty("defaultPrompt").GetString());
        Assert.True(prefs.GetProperty("confirmBeforeTransfer").GetBoolean());
    }

    [Fact]
    public async Task Provider_duplicate_name_delete_and_cross_tenant_update_fail()
    {
        var kit = new IdentityTestKit(fx);
        var (_, adminA, _) = await kit.TenantWithAdminAsync();
        var (_, adminB, _) = await kit.TenantWithAdminAsync();

        var body = new
        {
            name = "handoff-dup",
            displayName = "Dup",
            baseUrl = "https://dup.example",
            isEnabled = true,
            isDefault = false,
            openMode = "NewTab",
        };
        var created = await adminA.PostOkAsync("api/v1/handoff/admin/providers", body);
        var id = created.GetProperty("id").GetGuid();

        using (var dup = await adminA.PostAsync("api/v1/handoff/admin/providers", body))
        {
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        }

        using (var cross = await adminB.PutAsync($"api/v1/handoff/admin/providers/{id}", body))
        {
            Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        }

        using var del = await adminA.DeleteAsync($"api/v1/handoff/admin/providers/{id}");
        Assert.True(del.IsSuccessStatusCode);
        var list = await adminA.GetJsonAsync("api/v1/handoff/admin/providers");
        Assert.DoesNotContain(list.EnumerateArray(), p => p.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task Member_reads_handoff_config_max_length()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var cfg = await member.GetJsonAsync("api/v1/handoff/config");
        Assert.True(cfg.GetProperty("maxContentLength").GetInt32() > 0);
    }

    [Fact]
    public async Task Member_sees_merged_installation_providers_without_tenant_rows()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var list = await member.GetJsonAsync("api/v1/handoff/providers");
        Assert.NotEmpty(list.EnumerateArray());
        Assert.Contains(list.EnumerateArray(), p => p.TryGetProperty("isInstallationDefault", out var d) && d.GetBoolean());
    }

    [Fact]
    public async Task Preferences_reject_unknown_provider_id()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        using var put = await member.PutAsync("api/v1/handoff/preferences", new { preferredProviderId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
    }

    [Fact]
    public async Task Admin_merged_list_update_reorder_and_authz()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var adminList = await admin.GetJsonAsync("api/v1/handoff/admin/providers");
        Assert.Contains(adminList.EnumerateArray(), p => p.GetProperty("isInstallationDefault").GetBoolean());

        using (var forbidden = await member.GetAsync("api/v1/handoff/admin/providers"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        var a = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "reorder-a",
            displayName = "A",
            baseUrl = "https://a.example",
            isEnabled = true,
            isDefault = false,
            sortOrder = 10,
            openMode = "NewTab",
        });
        var b = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "reorder-b",
            displayName = "B",
            baseUrl = "https://b.example",
            isEnabled = true,
            isDefault = false,
            sortOrder = 20,
            openMode = "NewTab",
        });
        var idA = a.GetProperty("id").GetGuid();
        var idB = b.GetProperty("id").GetGuid();

        using var reorder = await admin.PutAsync("api/v1/handoff/admin/providers/reorder", new { orderedIds = new[] { idB, idA } });
        Assert.True(reorder.IsSuccessStatusCode);
        var reordered = await reorder.Content.ReadFromJsonAsync<JsonElement>(Browser.Json);
        Assert.Equal(2, reordered.GetProperty("updated").GetInt32());

        using var upd = await admin.PutAsync($"api/v1/handoff/admin/providers/{idA}", new
        {
            name = "reorder-a",
            displayName = "A Plus",
            baseUrl = "https://a.example",
            isEnabled = true,
            isDefault = true,
            sortOrder = 1,
            openMode = "NewTab",
        });
        Assert.True(upd.IsSuccessStatusCode);
        var updated = (await upd.Content.ReadFromJsonAsync<JsonElement>(Browser.Json))!;
        Assert.Equal("A Plus", updated.GetProperty("displayName").GetString());

        using var badReorder = await admin.PutAsync("api/v1/handoff/admin/providers/reorder", new { orderedIds = new[] { idA, Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.NotFound, badReorder.StatusCode);
    }

    [Fact]
    public async Task Preferences_read_update_and_validation()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var created = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "prefs-target",
            displayName = "Prefs",
            baseUrl = "https://prefs.example",
            isEnabled = true,
            isDefault = true,
            openMode = "NewTab",
        });
        var id = created.GetProperty("id").GetGuid();

        var empty = await member.GetJsonAsync("api/v1/handoff/preferences");
        Assert.False(empty.GetProperty("confirmBeforeTransfer").GetBoolean());

        var disabled = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "prefs-off",
            displayName = "Off",
            baseUrl = "https://off.example",
            isEnabled = false,
            isDefault = false,
            openMode = "NewTab",
        });
        var offId = disabled.GetProperty("id").GetGuid();

        using var badLast = await member.PutAsync("api/v1/handoff/preferences", new { lastProviderId = offId });
        Assert.Equal(HttpStatusCode.BadRequest, badLast.StatusCode);

        using var longPrompt = await member.PutAsync("api/v1/handoff/preferences", new { defaultPrompt = new string('x', 8001) });
        Assert.False(longPrompt.IsSuccessStatusCode);

        using var put = await member.PutAsync("api/v1/handoff/preferences", new
        {
            preferredProviderId = id,
            defaultPrompt = "Brief",
            confirmBeforeTransfer = true,
        });
        Assert.True(put.IsSuccessStatusCode);

        var prefs = await member.GetJsonAsync("api/v1/handoff/preferences");
        Assert.Equal("Brief", prefs.GetProperty("defaultPrompt").GetString());
        Assert.Equal(id, prefs.GetProperty("preferredProviderId").GetGuid());
    }

    [Fact]
    public async Task Tenant_override_replaces_installation_default_by_name()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var before = await member.GetJsonAsync("api/v1/handoff/providers");
        var chatgpt = before.EnumerateArray().First(p => p.GetProperty("name").GetString() == "chatgpt");
        Assert.True(chatgpt.GetProperty("isInstallationDefault").GetBoolean());

        await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "chatgpt",
            displayName = "ChatGPT (corp)",
            baseUrl = "https://chat.corp.example",
            isEnabled = true,
            isDefault = false,
            openMode = "NewTab",
        });

        var after = await member.GetJsonAsync("api/v1/handoff/providers");
        var single = after.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "chatgpt");
        Assert.False(single.GetProperty("isInstallationDefault").GetBoolean());
        Assert.Equal("https://chat.corp.example", single.GetProperty("baseUrl").GetString());
    }

    [Fact]
    public async Task Member_cannot_delete_provider()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        var created = await admin.PostOkAsync("api/v1/handoff/admin/providers", new
        {
            name = "del-test",
            displayName = "Del",
            baseUrl = "https://del.example",
            isEnabled = true,
            isDefault = false,
            openMode = "NewTab",
        });
        var id = created.GetProperty("id").GetGuid();

        using var forbidden = await member.DeleteAsync($"api/v1/handoff/admin/providers/{id}");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}