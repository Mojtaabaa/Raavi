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
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

/// <summary>Phase 3c.1 — security and lifecycle hardening for calendar agent operations (API pipeline).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class CalendarAgentOperationHardeningTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<JsonElement> CreateEventAsync(Browser b, string key, object body)
    {
        using var r = await b.PostAsync($"api/v1/spaces/{key}/calendar/events", body);
        return await ReadAsync(r);
    }

    private static Guid EId(JsonElement e) => e.GetProperty("id").GetGuid();

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "calendar-hardening",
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

    [Fact]
    public async Task Viewer_cannot_prepare_create_update_or_cancel()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (viewer, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = await ViewOnlySpaceForViewerAsync(admin, adminId, viewerId: (await viewer.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid());
        var ev = await CreateEventAsync(admin, key, new { title = "Locked", allDay = true, startDate = "2026-09-15" });
        var eventId = EId(ev);

        using var create = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCreate,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { spaceKey = key, title = "Nope", allDay = true, startDate = "2026-09-16" },
        });
        Assert.False(create.IsSuccessStatusCode);

        using var update = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventUpdate,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { eventId, title = "Nope" },
        });
        Assert.False(update.IsSuccessStatusCode);

        using var cancel = await viewer.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCancel,
            channel = AgentChannels.Mcp,
            clientId = "v",
            arguments = new { eventId },
        });
        Assert.False(cancel.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Cross_tenant_cannot_see_or_prepare_against_foreign_event()
    {
        var (_, adminA, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, adminB, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(adminA)).GetProperty("key").GetString()!;
        var ev = await CreateEventAsync(adminA, key, new { title = "Tenant A", allDay = true, startDate = "2026-09-01" });
        var eventId = EId(ev);

        var opId = await PrepareAsync(adminA, AgentOperationTypes.CalendarEventUpdate, new { eventId, title = "Still A" });

        using var otherGet = await adminB.GetAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(HttpStatusCode.NotFound, otherGet.StatusCode);

        using var otherPrepare = await adminB.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventUpdate,
            channel = AgentChannels.Mcp,
            clientId = "cross",
            arguments = new { eventId, title = "Hijack" },
        });
        Assert.False(otherPrepare.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Requester_permission_revoked_before_commit_fails()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        await GrantMemberEditAsync(admin, key, adminId, memberId);

        var opId = await PrepareAsync(member, AgentOperationTypes.CalendarEventCreate, new
        {
            spaceKey = key,
            title = "After revoke",
            allDay = true,
            startDate = "2026-09-20",
        });
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await RevokeMemberEditAsync(admin, key, adminId, memberId);

        using var commit = await member.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Pat_cannot_approve_or_reject_calendar_operation()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "calendar-pat");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var prepare = await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCreate,
            channel = AgentChannels.Mcp,
            clientId = "calendar-pat",
            arguments = new { spaceKey = key, title = "PAT ev", allDay = true, startDate = "2026-09-21" },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();

        using var approve = await pat.PostAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await Browser.AssertStatusAsync(approve, HttpStatusCode.Forbidden, "agent.approval_requires_session");
    }

    [Fact]
    public async Task Expired_approval_blocks_calendar_commit()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new { spaceKey = key, title = "Expired", allDay = true, startDate = "2026-09-22" });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await BackdateExpiryAsync(tenant, opId);
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.Conflict, "agent.expired");
    }

    [Fact]
    public async Task Prepare_create_does_not_add_occurrences_until_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var before = (await admin.GetJsonAsync($"api/v1/spaces/{key}/calendar/occurrences?from=2026-10-01&to=2026-10-31")).EnumerateArray().Count();

        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new
        {
            spaceKey = key,
            title = "Pending only",
            allDay = true,
            startDate = "2026-10-05",
        });
        var afterPrepare = (await admin.GetJsonAsync($"api/v1/spaces/{key}/calendar/occurrences?from=2026-10-01&to=2026-10-31")).EnumerateArray().Count();
        Assert.Equal(before, afterPrepare);

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var afterCommit = (await admin.GetJsonAsync($"api/v1/spaces/{key}/calendar/occurrences?from=2026-10-01&to=2026-10-31")).EnumerateArray().Count();
        Assert.Equal(before + 1, afterCommit);
    }

    [Fact]
    public async Task Duplicate_commit_on_create_is_idempotent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new { spaceKey = key, title = "Once", allDay = true, startDate = "2026-10-06" });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var status = (await admin.GetJsonAsync($"api/v1/agent-operations/{opId}")).GetProperty("status").GetString();
        Assert.Equal(AgentOperationStatus.Committed, status);
    }

    [Fact]
    public async Task Cancel_preview_distinguishes_occurrence_from_delete()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var series = await CreateEventAsync(admin, key, new
        {
            title = "Series",
            startDate = "2026-07-06",
            startTime = "09:00",
            endDate = "2026-07-06",
            endTime = "09:30",
            timeZone = "UTC",
            recurrence = new { frequency = "Weekly", interval = 1, weekDays = new[] { 1 }, calendar = "Gregorian", count = 4 },
        });
        var eventId = EId(series);

        var occOp = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCancel, new { eventId, occurrenceDate = "2026-07-13" });
        var occPreview = (await admin.GetJsonAsync($"api/v1/agent-operations/{occOp}")).GetProperty("preview");
        Assert.Equal("occurrence", occPreview.GetProperty("cancelMode").GetString());
        Assert.Equal("2026-07-13", occPreview.GetProperty("occurrenceDate").GetString());

        var delOp = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCancel, new { eventId });
        var delPreview = (await admin.GetJsonAsync($"api/v1/agent-operations/{delOp}")).GetProperty("preview");
        Assert.Equal("delete", delPreview.GetProperty("cancelMode").GetString());
    }

    [Fact]
    public async Task Invalid_occurrence_cancel_fails_without_deleting_series()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var series = await CreateEventAsync(admin, key, new
        {
            title = "Standup",
            startDate = "2026-07-06",
            startTime = "09:30",
            endDate = "2026-07-06",
            endTime = "09:45",
            timeZone = "UTC",
            recurrence = new { frequency = "Weekly", interval = 1, weekDays = new[] { 1, 3 }, calendar = "Gregorian", count = 6 },
        });
        var eventId = EId(series);

        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCancel, new { eventId, occurrenceDate = "2026-07-07" });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.False(commit.IsSuccessStatusCode);
        var op = await admin.GetJsonAsync($"api/v1/agent-operations/{opId}");
        Assert.Equal(AgentOperationStatus.Failed, op.GetProperty("status").GetString());
        Assert.Equal("calendar.occurrence_invalid", op.GetProperty("errorCode").GetString());

        using var stillThere = await admin.GetAsync($"api/v1/calendar/events/{eventId}");
        Assert.True(stillThere.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Meeting_create_via_agent_invites_workspace_member()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new
        {
            spaceKey = key,
            title = "Sprint",
            startDate = "2026-11-10",
            startTime = "14:00",
            endDate = "2026-11-10",
            endTime = "15:00",
            timeZone = "UTC",
            type = "Meeting",
            attendees = new[] { new { userId = memberId, optional = false } },
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        var done = await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var eventId = done.GetProperty("result").GetProperty("eventId").GetGuid();
        var loaded = await admin.GetJsonAsync($"api/v1/calendar/events/{eventId}");
        Assert.Equal("Meeting", loaded.GetProperty("type").GetString());
        Assert.Equal(1, loaded.GetProperty("attendees").GetArrayLength());
        Assert.Equal(memberId, loaded.GetProperty("attendees")[0].GetProperty("userId").GetGuid());
    }

    [Fact]
    public async Task Persian_recurrence_round_trip_via_agent_create()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new
        {
            spaceKey = key,
            title = "Month start",
            allDay = true,
            startDate = "2026-03-21",
            recurrence = new { frequency = "Monthly", calendar = "Persian", count = 3 },
        });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });

        var titles = (await admin.GetJsonAsync($"api/v1/spaces/{key}/calendar/occurrences?from=2026-03-01&to=2026-06-30"))
            .EnumerateArray()
            .Select(o => $"{o.GetProperty("startDate").GetString()} {o.GetProperty("title").GetString()}")
            .ToArray();
        Assert.Contains("2026-03-21 Month start", titles);
        Assert.Contains("2026-04-21 Month start", titles);
    }

    [Fact]
    public async Task Calendar_prepare_emits_requester_notification()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new { spaceKey = key, title = "Notify", allDay = true, startDate = "2026-10-10" });
        var userId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        var wiki = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{opId:N}:{AgentOperationNotificationPhases.PendingApproval}"));
        var eventId = new Guid(hash.AsSpan(0, 16));
        Assert.True(await wiki.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientId == userId && n.Kind == AgentNotificationKinds.Pending));
    }
}