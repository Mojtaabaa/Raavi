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
using Raavi.Wiki.Application.AgentOperations;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

/// <summary>Phase 3b.1 — security and business-rule coverage for task agent operations (API pipeline).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskAgentOperationHardeningTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static Guid TId(JsonElement t) => t.GetProperty("id").GetGuid();

    private static async Task<JsonElement> CreateTaskAsync(Browser b, string key, object body)
    {
        using var r = await b.PostAsync($"api/v1/spaces/{key}/tasks", body);
        return await ReadAsync(r);
    }

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "task-hardening",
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

    private static async Task RevokeMemberEditAsync(Browser admin, string spaceKey, Guid adminId, Guid userId)
    {
        var actions = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" };
        var grants = actions
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Append(new { subjectType = "User", subjectId = (Guid?)userId, action = "View", effect = "Allow" })
            .ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{spaceKey}/permissions", new { grants });
        await ReadAsync(put);
    }

    private static JsonElement? FindDoneTransition(JsonElement transitions)
    {
        foreach (var t in transitions.GetProperty("allowed").EnumerateArray())
        {
            var key = t.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() : null;
            var name = t.GetProperty("name").GetString();
            if (string.Equals(key, "done", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "complete", StringComparison.OrdinalIgnoreCase)
                || (name?.Contains("done", StringComparison.OrdinalIgnoreCase) ?? false))
            {
                return t;
            }
        }

        return transitions.GetProperty("allowed").GetArrayLength() > 0
            ? transitions.GetProperty("allowed")[0]
            : null;
    }

    [Fact]
    public async Task Requester_permission_revoked_before_commit_fails()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        await GrantMemberEditAsync(admin, key, adminId, memberId);
        var task = await CreateTaskAsync(admin, key, new { title = "Perm check" });
        var taskId = TId(task);

        var opId = await PrepareAsync(member, AgentOperationTypes.TaskUpdate, new { taskId, title = "After revoke" });
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await RevokeMemberEditAsync(admin, key, adminId, memberId);

        using var commit = await member.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Pat_cannot_approve_or_reject_task_operation()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "task-pat-hardening");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var prepare = await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskCreate,
            channel = AgentChannels.Mcp,
            clientId = "task-pat-hardening",
            arguments = new { spaceKey = key, title = "PAT task" },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();

        using var approve = await pat.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await Browser.AssertStatusAsync(approve, HttpStatusCode.Forbidden, "agent.approval_requires_session");

        using var reject = await pat.PostAsync($"api/v1/agent-operations/{opId}/reject", new { reason = "n" });
        await Browser.AssertStatusAsync(reject, HttpStatusCode.Forbidden, "agent.approval_requires_session");
    }

    [Fact]
    public async Task Cross_tenant_cannot_see_or_prepare_against_foreign_task()
    {
        var (tenantA, adminA, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, adminB, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(adminA)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(adminA, key, new { title = "Tenant A" });
        var taskId = TId(task);

        var opId = await PrepareAsync(adminA, AgentOperationTypes.TaskUpdate, new { taskId, title = "Still A" });

        using var otherGet = await adminB.GetAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(HttpStatusCode.NotFound, otherGet.StatusCode);

        using var otherPrepare = await adminB.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskUpdate,
            channel = AgentChannels.Mcp,
            clientId = "cross",
            arguments = new { taskId, title = "Hijack" },
        });
        Assert.False(otherPrepare.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Viewer_cannot_prepare_update_or_assign()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, viewerId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceForViewerAsync(admin, adminId, viewerId);
        var task = await CreateTaskAsync(admin, key, new { title = "View only" });
        var taskId = TId(task);

        using var upd = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskUpdate,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { taskId, title = "Nope" },
        });
        Assert.False(upd.IsSuccessStatusCode);

        using var asn = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskAssign,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { taskId, assigneeId = viewerId },
        });
        Assert.False(asn.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Expired_approval_blocks_task_commit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "Expired" });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await BackdateExpiryAsync(tenant, opId);
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Conflict, "agent.expired");
    }

    [Fact]
    public async Task Create_with_invalid_parent_fails_at_commit_without_mutation()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "Orphan", parentTaskId = Guid.NewGuid() });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
        var op = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(AgentOperationStatus.Failed, op.GetProperty("status").GetString());
        Assert.Equal("task.parent_invalid", op.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Update_parent_cycle_fails_at_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var parent = await CreateTaskAsync(admin, key, new { title = "Root" });
        var child = await CreateTaskAsync(admin, key, new { title = "Child", parentTaskId = TId(parent) });

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskUpdate, new { taskId = TId(parent), parentTaskId = TId(child) });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
        var op = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal("task.parent_invalid", op.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Hierarchy_too_deep_fails_at_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        Guid? parentId = null;
        for (var i = 0; i < WorkTask.MaxParentDepth; i++)
        {
            var t = await CreateTaskAsync(admin, key, new { title = $"L{i}", parentTaskId = parentId });
            parentId = TId(t);
        }

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "Too deep", parentTaskId = parentId });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
        var op = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal("task.parent_too_deep", op.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Transition_blocked_by_mandatory_checklist_marks_operation_failed()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "Checklist gate", blockCompleteWhenMandatoryIncomplete = true });
        var taskId = TId(task);
        var list = await ReadAsync(await admin.PostAsync($"api/v1/tasks/{taskId}/checklists", new { title = "Gate" }));
        await ReadAsync(await admin.PostAsync($"api/v1/task-checklists/{list.GetProperty("id").GetGuid()}/items", new { title = "Required", isRequired = true }));

        var transitions = await admin.GetJsonAsync($"api/v1/tasks/{taskId}/transitions");
        var move = FindDoneTransition(transitions);
        Assert.NotNull(move);

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskTransition, new
        {
            taskId,
            transitionKey = move!.Value.GetProperty("key").GetString(),
            toStatusId = move.Value.GetProperty("toStatusId").GetGuid(),
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Conflict, "task.mandatory_incomplete");

        var op = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(AgentOperationStatus.Failed, op.GetProperty("status").GetString());
        Assert.Equal("task.mandatory_incomplete", op.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Transition_blocked_by_open_children_marks_operation_failed()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var parent = await CreateTaskAsync(admin, key, new { title = "Parent", blockCompleteWhenOpenChildren = true });
        await CreateTaskAsync(admin, key, new { title = "Child", parentTaskId = TId(parent) });
        var transitions = await admin.GetJsonAsync($"api/v1/tasks/{TId(parent)}/transitions");
        var move = FindDoneTransition(transitions);
        Assert.NotNull(move);

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskTransition, new
        {
            taskId = TId(parent),
            transitionKey = move!.Value.GetProperty("key").GetString(),
            toStatusId = move.Value.GetProperty("toStatusId").GetGuid(),
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Conflict, "task.open_children");

        var op = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(AgentOperationStatus.Failed, op.GetProperty("status").GetString());
        Assert.Equal("task.open_children", op.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Assign_multiple_responsible_and_invalid_user_fail_at_commit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, _, id1) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var (_, _, id2) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "Assign rules" });
        var taskId = TId(task);

        var multiOp = await PrepareAsync(admin, AgentOperationTypes.TaskAssign, new
        {
            taskId,
            assignees = new[]
            {
                new { userId = id1, role = "Responsible", isPrimary = true },
                new { userId = id2, role = "Responsible", isPrimary = false },
            },
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{multiOp}/approve", new { });
        using (var commit = await admin.PostAsync($"api/v1/agent-operations/{multiOp}/commit", new { }))
        {
            Assert.False(commit.IsSuccessStatusCode);
            var op = await admin.GetJsonAsync($"api/v1/agent-operations/{multiOp}");
            Assert.Equal("task.multiple_responsible", op.GetProperty("errorCode").GetString());
        }

        var strangerOp = await PrepareAsync(admin, AgentOperationTypes.TaskAssign, new { taskId, assigneeId = Guid.NewGuid() });
        await admin.PostOkAsync($"api/v1/agent-operations/{strangerOp}/approve", new { });
        using var strangerCommit = await admin.PostAsync($"api/v1/agent-operations/{strangerOp}/commit", new { });
        Assert.False(strangerCommit.IsSuccessStatusCode);
        var err = await admin.GetJsonAsync($"api/v1/agent-operations/{strangerOp}");
        Assert.Equal("task.assignee_invalid", err.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Time_log_via_agent_updates_actual_spent_and_commit_is_idempotent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "Time" });
        var taskId = TId(task);

        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskTimeLog, new { taskId, durationMinutes = 45 });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });

        var summary = await admin.GetJsonAsync($"api/v1/tasks/{taskId}/time");
        Assert.Equal(45, summary.GetProperty("totalMinutes").GetInt32());
        Assert.True(summary.GetProperty("actualSpentMatchesEntries").GetBoolean());
        Assert.Equal(1, summary.GetProperty("items").GetArrayLength());
        Assert.Equal(adminId, summary.GetProperty("items")[0].GetProperty("userId").GetGuid());
    }

    [Fact]
    public async Task Confidential_task_blocks_outsider_agent_update_prepare()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (outsider, _, outsiderId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceForViewerAsync(admin, adminId, outsiderId);
        var created = await CreateTaskAsync(admin, key, new { title = "Secret", visibility = "Confidential" });
        var taskId = TId(created);

        using var prep = await outsider.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskUpdate,
            channel = AgentChannels.Mcp,
            clientId = "conf",
            arguments = new { taskId, title = "Hacked" },
        });
        Assert.Equal(HttpStatusCode.NotFound, prep.StatusCode);
    }

    [Fact]
    public async Task Task_prepare_emits_requester_notification()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "Notify task" });
        var userId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var wiki = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{opId:N}:{AgentOperationNotificationPhases.PendingApproval}"));
        var eventId = new Guid(hash.AsSpan(0, 16));
        Assert.True(await wiki.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientId == userId && n.Kind == AgentNotificationKinds.Pending));
    }
}