using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class CalendarAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<JsonElement> CreateEventAsync(Browser b, string key, object body)
    {
        using var r = await b.PostAsync($"api/v1/spaces/{key}/calendar/events", body);
        return await ReadAsync(r);
    }

    private static Guid EventId(JsonElement e) => e.GetProperty("id").GetGuid();

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments)
    {
        var prepare = await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "calendar-agent-test",
            arguments,
        });
        return prepare.GetProperty("operationId").GetGuid();
    }

    private static async Task<JsonElement> CommitRoundTripAsync(Browser b, Guid opId)
    {
        await b.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        return await b.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
    }

    [Fact]
    public async Task Create_update_and_cancel_entire_event_via_agent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var createOp = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCreate, new
        {
            spaceKey = key,
            title = "Agent meet",
            startDate = "2026-08-01",
            startTime = "10:00",
            endDate = "2026-08-01",
            endTime = "11:00",
            timeZone = "UTC",
            type = "Meeting",
        });
        var commitCreate = await CommitRoundTripAsync(admin, createOp);
        var eventId = commitCreate.GetProperty("result").GetProperty("eventId").GetGuid();

        var updateOp = await PrepareAsync(admin, AgentOperationTypes.CalendarEventUpdate, new { eventId, title = "Agent meet v2", location = "Room A" });
        await CommitRoundTripAsync(admin, updateOp);
        var loaded = await admin.GetJsonAsync($"api/v1/calendar/events/{eventId}");
        Assert.Equal("Agent meet v2", loaded.GetProperty("title").GetString());
        Assert.Equal("Room A", loaded.GetProperty("location").GetString());

        var cancelOp = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCancel, new { eventId });
        await CommitRoundTripAsync(admin, cancelOp);
        using var gone = await admin.GetAsync($"api/v1/calendar/events/{eventId}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Cancel_single_occurrence_of_recurring_series()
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
        var eventId = EventId(series);

        var cancelOp = await PrepareAsync(admin, AgentOperationTypes.CalendarEventCancel, new { eventId, occurrenceDate = "2026-07-08" });
        await CommitRoundTripAsync(admin, cancelOp);

        var window = await admin.GetJsonAsync($"api/v1/spaces/{key}/calendar/occurrences?from=2026-07-01&to=2026-07-14");
        var titles = window.EnumerateArray().Select(o => $"{o.GetProperty("startDate").GetString()} {o.GetProperty("title").GetString()}").ToArray();
        Assert.DoesNotContain("2026-07-08 Standup", titles);
    }

    [Fact]
    public async Task Stale_revision_blocks_calendar_update_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var ev = await CreateEventAsync(admin, key, new { title = "Race", allDay = true, startDate = "2026-08-05" });
        var eventId = EventId(ev);
        var rev = ev.GetProperty("revision").GetInt32();

        var opId = await PrepareAsync(admin, AgentOperationTypes.CalendarEventUpdate, new { eventId, title = "Stale" });
        using var direct = await admin.SendAsync(HttpMethod.Put, $"api/v1/calendar/events/{eventId}", new { title = "Direct", allDay = true, startDate = "2026-08-05" }, withXsrf: true, ifMatch: $"\"r{rev}\"");
        await ReadAsync(direct);

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.PreconditionFailed, "precondition.failed");
    }
}