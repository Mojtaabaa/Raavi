using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Agents.Persistence;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class GovernanceAgentOperationHardeningTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static Guid Id(JsonElement p) => p.GetProperty("id").GetGuid();

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "gov-hardening",
            arguments,
        })).GetProperty("operationId").GetGuid();

    private async Task BackdateExpiryAsync(IdentityTestKit.TestTenant tenant, Guid opId)
    {
        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var db = scope.ServiceProvider.GetRequiredService<AgentsDbContext>();
        await db.Operations.Where(o => o.Id == opId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.ExpiresAt, _ => DateTimeOffset.UtcNow.AddHours(-1)));
    }

    private static async Task<string> ViewOnlySpaceForViewerAsync(Browser admin, Guid adminId, Guid viewerId)
    {
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        var grants = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" }
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Append(new { subjectType = "User", subjectId = (Guid?)viewerId, action = "View", effect = "Allow" }).ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{key}/permissions", new { grants });
        await ReadAsync(put);
        return key;
    }

    private static async Task GrantMemberEditAsync(Browser admin, string spaceKey, Guid adminId, Guid userId)
    {
        var actions = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" };
        var grants = actions
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Concat(new[] { "View", "Edit", "Create", "Comment" }.Select(a => (object)new { subjectType = "User", subjectId = (Guid?)userId, action = a, effect = "Allow" }))
            .ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{spaceKey}/permissions", new { grants });
        await ReadAsync(put);
    }

    private static async Task RevokeMemberEditAsync(Browser admin, string spaceKey, Guid adminId, Guid userId)
    {
        var actions = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" };
        var grants = actions
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Append(new { subjectType = "User", subjectId = (Guid?)userId, action = "View", effect = "Allow" }).ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{spaceKey}/permissions", new { grants });
        await ReadAsync(put);
    }

    [Fact]
    public async Task Viewer_cannot_prepare_governance_operations()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var viewerId = (await viewer.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceForViewerAsync(admin, adminId, viewerId);
        var a = await CreatePageAsync(admin, key, "A");
        var b = await CreatePageAsync(admin, key, "B");
        var aId = Id(a);

        using var create = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentRelationshipCreate,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { sourceContentId = aId, targetContentId = Id(b), relationshipType = "RelatedTo" },
        });
        Assert.False(create.IsSuccessStatusCode);

        using var gov = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentGovernanceUpdate,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { pageId = aId, classification = "Internal" },
        });
        Assert.False(gov.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Cross_tenant_prepare_fails()
    {
        var (_, adminA, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, adminB, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(adminA)).GetProperty("key").GetString()!;
        var a = await CreatePageAsync(adminA, key, "A");
        var b = await CreatePageAsync(adminA, key, "B");

        using var prepare = await adminB.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentRelationshipCreate,
            channel = AgentChannels.Mcp,
            clientId = "x",
            arguments = new { sourceContentId = Id(a), targetContentId = Id(b), relationshipType = "RelatedTo" },
        });
        Assert.False(prepare.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Invisible_target_blocks_prepare()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var open = await CreateSpaceAsync(admin, visibility: "Open");
        var secret = await CreateSpaceAsync(admin, visibility: "Private", name: "Secret");
        var openPage = await CreatePageAsync(member, open.GetProperty("key").GetString()!, "Open notes");
        var secretPage = await CreatePageAsync(admin, secret.GetProperty("key").GetString()!, "Secret notes");

        using var prepare = await member.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentRelationshipCreate,
            channel = AgentChannels.Mcp,
            clientId = "hidden-target",
            arguments = new { sourceContentId = Id(openPage), targetContentId = Id(secretPage), relationshipType = "References" },
        });
        await Browser.AssertStatusAsync(prepare, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Self_link_and_duplicate_blocked()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Solo");
        var pageId = Id(page);

        using var selfLink = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentRelationshipCreate,
            channel = AgentChannels.Mcp,
            clientId = "self",
            arguments = new { sourceContentId = pageId, targetContentId = pageId, relationshipType = "RelatedTo" },
        });
        await Browser.AssertStatusAsync(selfLink, HttpStatusCode.BadRequest, "relationship.self");

        var other = await CreatePageAsync(admin, key, "Other");
        using var direct = await admin.PostAsync($"api/v1/content/{pageId}/relationships", new { relationshipType = "References", targetContentId = Id(other) });
        await ReadAsync(direct);

        using var dup = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentRelationshipCreate,
            channel = AgentChannels.Mcp,
            clientId = "dup",
            arguments = new { sourceContentId = pageId, targetContentId = Id(other), relationshipType = "References" },
        });
        await Browser.AssertStatusAsync(dup, HttpStatusCode.Conflict, "relationship.duplicate");
    }

    [Fact]
    public async Task Edit_revoked_before_commit_fails()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        await GrantMemberEditAsync(admin, key, adminId, memberId);
        var a = await CreatePageAsync(admin, key, "A");
        var b = await CreatePageAsync(admin, key, "B");

        var opId = await PrepareAsync(member, AgentOperationTypes.ContentRelationshipCreate, new
        {
            sourceContentId = Id(a),
            targetContentId = Id(b),
            relationshipType = "DependsOn",
        });
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await RevokeMemberEditAsync(admin, key, adminId, memberId);

        using var commit = await member.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Prepare_create_does_not_add_relationships_until_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var a = await CreatePageAsync(admin, key, "A");
        var b = await CreatePageAsync(admin, key, "B");
        var aId = Id(a);
        var before = (await admin.GetJsonAsync($"api/v1/content/{aId}/relationships")).EnumerateArray().Count();

        var opId = await PrepareAsync(admin, AgentOperationTypes.ContentRelationshipCreate, new
        {
            sourceContentId = aId,
            targetContentId = Id(b),
            relationshipType = "RelatedTo",
        });
        var afterPrepare = (await admin.GetJsonAsync($"api/v1/content/{aId}/relationships")).EnumerateArray().Count();
        Assert.Equal(before, afterPrepare);

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.Equal(before + 1, (await admin.GetJsonAsync($"api/v1/content/{aId}/relationships")).EnumerateArray().Count());
    }

    [Fact]
    public async Task Expired_approval_blocks_commit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "G");
        var opId = await PrepareAsync(admin, AgentOperationTypes.ContentGovernanceUpdate, new { pageId = Id(page), lifecycleStatus = "InReview" });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await BackdateExpiryAsync(tenant, opId);
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Conflict, "agent.expired");
    }

    [Fact]
    public async Task Pat_cannot_approve_governance_operation()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "gov-pat");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "P");
        var prepare = await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentGovernanceUpdate,
            channel = AgentChannels.Mcp,
            clientId = "pat",
            arguments = new { pageId = Id(page), classification = "Internal" },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();
        using var approve = await pat.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await Browser.AssertStatusAsync(approve, HttpStatusCode.Forbidden, "agent.approval_requires_session");
    }

    [Fact]
    public async Task Invalid_relationship_type_rejected()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var a = await CreatePageAsync(admin, key, "A");
        var b = await CreatePageAsync(admin, key, "B");
        using var prepare = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentRelationshipCreate,
            channel = AgentChannels.Mcp,
            clientId = "bad-type",
            arguments = new { sourceContentId = Id(a), targetContentId = Id(b), relationshipType = "Not@Valid" },
        });
        await Browser.AssertStatusAsync(prepare, HttpStatusCode.BadRequest, "relationship.type_invalid");
    }

    [Fact]
    public async Task Governance_update_requires_at_least_one_field()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var page = await CreatePageAsync(admin, key, "Empty gov");
        using var prepare = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.ContentGovernanceUpdate,
            channel = AgentChannels.Mcp,
            clientId = "empty",
            arguments = new { pageId = Id(page) },
        });
        await Browser.AssertStatusAsync(prepare, HttpStatusCode.BadRequest, "agent.args_invalid");
    }
}