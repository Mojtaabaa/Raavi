using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

/// <summary>Pre-production: calendarId agent create must match <see cref="CalendarService.EnsureCanCreateOnCalendarAsync"/> (Create grant, not list visibility).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class CalendarAgentOperationCalendarIdGrantTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<Guid> MeAsync(Browser b) => (await b.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();

    private static async Task<Guid> PrepareAsync(Browser b, object arguments) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCreate,
            channel = AgentChannels.Mcp,
            clientId = "calendar-id-grant",
            arguments,
        })).GetProperty("operationId").GetGuid();

    private static object CreateArgs(Guid calendarId) => new
    {
        calendarId,
        title = "Agent on calendar",
        allDay = true,
        startDate = "2026-12-10",
    };

    private static async Task<Guid> PersonalCalendarAsync(Browser owner, string name = "Shared desk")
    {
        var cal = await ReadAsync(await owner.PostAsync("api/v1/calendars", new { scope = "Personal", name, color = "#336699" }));
        return cal.GetProperty("id").GetGuid();
    }

    private static async Task PutGrantAsync(Browser owner, Guid calendarId, Guid userId, string grant)
    {
        using var put = await owner.PutAsync($"api/v1/calendars/{calendarId}/grants", new { subjectType = "User", subjectId = userId, grant });
        await ReadAsync(put);
    }

    [Fact]
    public async Task User_with_Create_grant_can_prepare_and_commit_on_target_calendar()
    {
        var (tenant, owner, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, owner);
        var calendarId = await PersonalCalendarAsync(owner);
        await PutGrantAsync(owner, calendarId, memberId, "Create");

        var opId = await PrepareAsync(member, CreateArgs(calendarId));
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        var commit = await member.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var eventId = commit.GetProperty("result").GetProperty("eventId").GetGuid();

        Assert.Equal(
            ["2026-12-10 Agent on calendar"],
            await TitlesAsync(member, $"api/v1/calendar/occurrences?from=2026-12-10&to=2026-12-10&calendarIds={calendarId}"));
        var loaded = await member.GetJsonAsync($"api/v1/calendar/events/{eventId}");
        Assert.Equal(calendarId, loaded.GetProperty("calendarId").GetGuid());
    }

    [Fact]
    public async Task View_grant_allows_listing_but_blocks_prepare_on_calendarId()
    {
        var (tenant, owner, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, owner);
        var calendarId = await PersonalCalendarAsync(owner);
        await PutGrantAsync(owner, calendarId, memberId, "View");

        Assert.Contains(calendarId, (await member.GetJsonAsync("api/v1/calendars")).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()));

        using var prepare = await member.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCreate,
            channel = AgentChannels.Mcp,
            clientId = "view-only",
            arguments = CreateArgs(calendarId),
        });
        await Browser.AssertStatusAsync(prepare, HttpStatusCode.NotFound, "calendar.not_found");
    }

    [Fact]
    public async Task Create_on_one_calendar_does_not_authorize_another()
    {
        var (tenant, owner, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, owner);
        var calA = await PersonalCalendarAsync(owner, "A");
        var calB = await PersonalCalendarAsync(owner, "B");
        await PutGrantAsync(owner, calA, memberId, "Create");

        using var prepare = await member.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCreate,
            channel = AgentChannels.Mcp,
            clientId = "wrong-cal",
            arguments = CreateArgs(calB),
        });
        await Browser.AssertStatusAsync(prepare, HttpStatusCode.NotFound, "calendar.not_found");
    }

    [Fact]
    public async Task Create_grant_revoked_before_commit_fails()
    {
        var (tenant, owner, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, owner);
        var calendarId = await PersonalCalendarAsync(owner);
        await PutGrantAsync(owner, calendarId, memberId, "Create");

        var opId = await PrepareAsync(member, CreateArgs(calendarId));
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await PutGrantAsync(owner, calendarId, memberId, "View");

        using var commit = await member.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.NotFound, "calendar.not_found");
    }

    [Fact]
    public async Task Cross_tenant_calendarId_prepare_fails()
    {
        var (_, adminA, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, adminB, _) = await _kit.Identity.TenantWithAdminAsync();
        var calendarId = await PersonalCalendarAsync(adminA);

        using var prepare = await adminB.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.CalendarEventCreate,
            channel = AgentChannels.Mcp,
            clientId = "cross-tenant-cal",
            arguments = CreateArgs(calendarId),
        });
        await Browser.AssertStatusAsync(prepare, HttpStatusCode.NotFound, "calendar.not_found");
    }

    [Fact]
    public async Task Space_key_create_path_unchanged_for_editor()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (member, _, memberId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = await MeAsync(admin);
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        var grants = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" }
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" })
            .Concat(new[] { "View", "Edit", "Create", "Comment" }.Select(a => (object)new { subjectType = "User", subjectId = (Guid?)memberId, action = a, effect = "Allow" }))
            .ToList();
        using var put = await admin.PutAsync($"api/v1/spaces/{key}/permissions", new { grants });
        await ReadAsync(put);

        var opId = await PrepareAsync(member, new { spaceKey = key, title = "Space path", allDay = true, startDate = "2026-12-11" });
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await member.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.Single((await member.GetJsonAsync($"api/v1/spaces/{key}/calendar/occurrences?from=2026-12-11&to=2026-12-11")).EnumerateArray());
    }

    private static async Task<string[]> TitlesAsync(Browser b, string url) =>
        (await b.GetJsonAsync(url)).EnumerateArray().Select(o => $"{o.GetProperty("startDate").GetString()} {o.GetProperty("title").GetString()}").ToArray();
}