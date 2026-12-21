using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Features;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Api;

public sealed record ExcludeOccurrenceRequest(DateOnly Date);

public sealed record LinkCalendarPageRequest(Guid PageId);

/// <summary>Space calendars (docs/api/WIKI_API.md §Calendar). Tenant host only.</summary>
public static class CalendarEndpoints
{
    public static void MapCalendarEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser).RequireRaaviFeature(RaaviFeatures.Calendar);

        g.MapGet("/calendars/public", async (CalendarService svc, CancellationToken ct) =>
            (await svc.EnsurePublicCalendarAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/calendars", async (string? spaceKey, bool? includeArchived, CalendarService svc, CancellationToken ct) =>
            (await svc.ListCalendarsAsync(spaceKey, includeArchived == true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/calendars", async (string key, bool? includeArchived, CalendarService svc, CancellationToken ct) =>
            (await svc.ListCalendarsAsync(key, includeArchived == true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendars", async (CalendarRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.CreateCalendarAsync(body, ct).ConfigureAwait(false)).ToHttp(c => Results.Created($"/api/v1/calendars/{c.Id}", c)));

        g.MapPut("/calendars/{id:guid}", async (Guid id, CalendarRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.UpdateCalendarAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendars/{id:guid}/archive", async (Guid id, CalendarService svc, CancellationToken ct) =>
            (await svc.ArchiveCalendarAsync(id, restore: false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendars/{id:guid}/restore", async (Guid id, CalendarService svc, CancellationToken ct) =>
            (await svc.ArchiveCalendarAsync(id, restore: true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendars/{id:guid}/purge", async (Guid id, CalendarHardDeleteRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.HardDeleteCalendarAsync(id, body, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/calendars/{id:guid}/grants", async (Guid id, CalendarService svc, CancellationToken ct) =>
            (await svc.ListGrantsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/calendars/{id:guid}/grants", async (Guid id, CalendarGrantRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.PutGrantAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/calendars/{id:guid}/grants/{grantId:guid}", async (Guid id, Guid grantId, CalendarService svc, CancellationToken ct) =>
            (await svc.DeleteGrantAsync(id, grantId, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/calendar/preferences", async (CalendarService svc, CancellationToken ct) =>
            (await svc.GetPrefsAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/calendar/preferences", async (CalendarUserPrefsRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.UpdatePrefsAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/calendar/occurrences", async (DateOnly from, DateOnly to, string? calendarIds, string? q, string? type, string? sourceKind, CalendarService svc, CancellationToken ct) =>
            (await svc.OccurrencesAsync(null, from, to, ct, ParseIds(calendarIds), q, type, sourceKind).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/calendar/occurrences", async (string key, DateOnly from, DateOnly to, string? calendarIds, string? q, string? type, string? sourceKind, CalendarService svc, CancellationToken ct) =>
            (await svc.OccurrencesAsync(key, from, to, ct, ParseIds(calendarIds), q, type, sourceKind).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendars/{id:guid}/import", async (Guid id, CalendarImportRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.ImportAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/calendars/{id:guid}/subscriptions", async (Guid id, CalendarService svc, CancellationToken ct) =>
            (await svc.ListSubscriptionsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendars/{id:guid}/subscriptions", async (Guid id, CreateIcsSubscriptionRequest body, CalendarService svc, CancellationToken ct) =>
            (await svc.CreateSubscriptionAsync(id, body, ct).ConfigureAwait(false)).ToHttp(s => Results.Created($"/api/v1/calendars/{id}/subscriptions/{s.Id}", s)));

        g.MapDelete("/calendars/{calId:guid}/subscriptions/{subId:guid}", async (Guid calId, Guid subId, CalendarService svc, CancellationToken ct) =>
            (await svc.DeleteSubscriptionAsync(calId, subId, ct).ConfigureAwait(false)).ToHttp());

        g.MapPost("/calendars/{id:guid}/events", async (Guid id, CalendarEventRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateOnCalendarAsync(id, body, ct).ConfigureAwait(false)).ToHttp(e =>
            {
                ETags.Set(http.Response, e.Revision);
                return Results.Created($"/api/v1/calendar/events/{e.Id}", e);
            }));

        g.MapPost("/spaces/{key}/calendar/events", async (string key, CalendarEventRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(e =>
            {
                ETags.Set(http.Response, e.Revision);
                return Results.Created($"/api/v1/calendar/events/{e.Id}", e);
            }));

        g.MapGet("/spaces/{key}/calendar/export", async (string key, CalendarService svc, CancellationToken ct) =>
            (await svc.ExportAsync(key, ct).ConfigureAwait(false)).ToHttp(e => Results.File(e.Data, "text/calendar; charset=utf-8", e.FileName)));

        g.MapGet("/calendar/events/{id:guid}", async (Guid id, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision)));

        g.MapPut("/calendar/events/{id:guid}", async (Guid id, CalendarEventRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapPost("/calendar/events/{id:guid}/exclusions", async (Guid id, ExcludeOccurrenceRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.ExcludeAsync(id, body.Date, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision)));

        g.MapPost("/calendar/events/{id:guid}/move", async (Guid id, CalendarMoveRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.MoveAsync(id, body, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision)));

        g.MapPost("/calendar/events/{id:guid}/rsvp", async (Guid id, CalendarRsvpRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.RsvpAsync(id, body, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision)));

        g.MapGet("/calendar/events/{id:guid}/tasks", async (Guid id, MeetingActionService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/calendar/events/{id:guid}/tasks", async (Guid id, MeetingActionRequest body, MeetingActionService svc, CancellationToken ct) =>
            (await svc.CaptureAsync(id, body, ct).ConfigureAwait(false)).ToHttp(t => Results.Created($"/api/v1/tasks/{t.Id}", t)));

        g.MapPost("/calendar/events/{id:guid}/link-page", async (Guid id, LinkCalendarPageRequest body, CalendarService svc, HttpContext http, CancellationToken ct) =>
            (await svc.LinkPageAsync(id, body.PageId, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision)));

        g.MapDelete("/calendar/events/{id:guid}", async (Guid id, CalendarService svc, CancellationToken ct) => (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        // ── Personal calendar connections (Outlook / Google OAuth) ─────────────────────
        g.MapGet("/calendar/connections/providers", (PersonalCalendarService svc) => Results.Ok(svc.GetProviders()));

        g.MapGet("/calendar/connections", async (PersonalCalendarService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListAsync(ct).ConfigureAwait(false)));

        g.MapGet("/calendar/connections/outlook/authorize", (PersonalCalendarService svc, HttpRequest req) =>
        {
            var redirectUri = $"{req.Scheme}://{req.Host}/api/v1/calendar/connections/outlook/callback";
            return svc.GetOutlookAuthorizeUrl(redirectUri).ToHttp(url => Results.Ok(new { url }));
        });

        g.MapGet("/calendar/connections/google/authorize", (PersonalCalendarService svc, HttpRequest req) =>
        {
            var redirectUri = $"{req.Scheme}://{req.Host}/api/v1/calendar/connections/google/callback";
            return svc.GetGoogleAuthorizeUrl(redirectUri).ToHttp(url => Results.Ok(new { url }));
        });

        g.MapGet("/calendar/connections/outlook/callback", async (string code, string state, PersonalCalendarService svc, HttpRequest req, CancellationToken ct) =>
        {
            var redirectUri = $"{req.Scheme}://{req.Host}/api/v1/calendar/connections/outlook/callback";
            return (await svc.HandleOutlookCallbackAsync(code, state, redirectUri, ct).ConfigureAwait(false))
                .ToHttp(dto => Results.Ok(dto));
        });

        g.MapGet("/calendar/connections/google/callback", async (string code, string state, PersonalCalendarService svc, HttpRequest req, CancellationToken ct) =>
        {
            var redirectUri = $"{req.Scheme}://{req.Host}/api/v1/calendar/connections/google/callback";
            return (await svc.HandleGoogleCallbackAsync(code, state, redirectUri, ct).ConfigureAwait(false))
                .ToHttp(dto => Results.Ok(dto));
        });

        g.MapDelete("/calendar/connections/{provider}", async (string provider, PersonalCalendarService svc, CancellationToken ct) =>
            (await svc.DisconnectAsync(provider, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/integrations/google/tasks", async (GoogleTasksService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapGet("/integrations/microsoft/todo/tasks", async (MicrosoftTodoService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPost("/calendar/scheduling-assistant", async (SchedulingRequest body, SchedulingAssistant svc, CancellationToken ct) =>
            (await svc.FindSlotsAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }

    private static List<Guid>? ParseIds(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return null;
        }

        var list = new List<Guid>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(part, out var id))
            {
                list.Add(id);
            }
        }

        return list.Count == 0 ? null : list;
    }
}
