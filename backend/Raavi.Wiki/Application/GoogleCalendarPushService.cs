using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Pushes non-recurring personal-calendar events to Google Calendar when the user has OAuth linked.</summary>
public sealed class GoogleCalendarPushService(
    WikiDbContext db,
    PersonalCalendarService personalCalendar,
    IHttpClientFactory clients)
{
    public const string SourceUidPrefix = "google:";

    public async Task TryPushAfterSaveAsync(Guid eventId, Guid actorUserId, CancellationToken ct)
    {
        var ev = await db.CalendarEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct).ConfigureAwait(false);
        if (ev is null || ev.RecurFrequency != RecurrenceFrequency.None)
        {
            return;
        }

        var cal = await db.Calendars.AsNoTracking().FirstOrDefaultAsync(c => c.Id == ev.CalendarId, ct).ConfigureAwait(false);
        if (cal is null || cal.Scope != CalendarScope.Personal || cal.OwnerUserId != actorUserId)
        {
            return;
        }

        var token = await personalCalendar.GetValidAccessTokenAsync(actorUserId, "google", ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var tracked = await db.CalendarEvents.FirstAsync(e => e.Id == eventId, ct).ConfigureAwait(false);
        var googleId = tracked.SourceUid is { } uid && uid.StartsWith(SourceUidPrefix, StringComparison.Ordinal)
            ? uid[SourceUidPrefix.Length..]
            : null;

        try
        {
            var client = clients.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            if (ev.Status == CalendarEventStatus.Cancelled)
            {
                if (googleId is not null)
                {
                    await client.DeleteAsync($"https://www.googleapis.com/calendar/v3/calendars/primary/events/{Uri.EscapeDataString(googleId)}", ct).ConfigureAwait(false);
                }

                return;
            }

            var body = BuildJson(ev);
            if (googleId is null)
            {
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var resp = await client.PostAsync("https://www.googleapis.com/calendar/v3/calendars/primary/events", content, ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                {
                    return;
                }

                await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
                if (doc.RootElement.TryGetProperty("id", out var idEl))
                {
                    tracked.SetSourceUid(SourceUidPrefix + idEl.GetString());
                    await db.SaveChangesAsync(ct).ConfigureAwait(false);
                }
            }
            else
            {
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var patch = new HttpRequestMessage(
                    HttpMethod.Patch,
                    $"https://www.googleapis.com/calendar/v3/calendars/primary/events/{Uri.EscapeDataString(googleId)}") { Content = content };
                _ = await client.SendAsync(patch, ct).ConfigureAwait(false);
            }
        }
        catch (HttpRequestException)
        {
            /* push is best-effort */
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            /* timeout */
        }
    }

    /// <summary>Best-effort delete on Google before the Raavi row is removed.</summary>
    public async Task TryRemoveBeforeDeleteAsync(Guid eventId, Guid actorUserId, CancellationToken ct)
    {
        var ev = await db.CalendarEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct).ConfigureAwait(false);
        if (ev is null || ev.RecurFrequency != RecurrenceFrequency.None)
        {
            return;
        }

        var cal = await db.Calendars.AsNoTracking().FirstOrDefaultAsync(c => c.Id == ev.CalendarId, ct).ConfigureAwait(false);
        if (cal is null || cal.Scope != CalendarScope.Personal || cal.OwnerUserId != actorUserId)
        {
            return;
        }

        if (ev.SourceUid is not { } uid || !uid.StartsWith(SourceUidPrefix, StringComparison.Ordinal))
        {
            return;
        }

        var googleId = uid[SourceUidPrefix.Length..];
        var token = await personalCalendar.GetValidAccessTokenAsync(actorUserId, "google", ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        try
        {
            var client = clients.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            await client.DeleteAsync(
                $"https://www.googleapis.com/calendar/v3/calendars/primary/events/{Uri.EscapeDataString(googleId)}",
                ct).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            /* push is best-effort */
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            /* timeout */
        }
    }

    private static string BuildJson(CalendarEvent ev)
    {
        if (ev.IsAllDay)
        {
            return JsonSerializer.Serialize(new
            {
                summary = ev.Title,
                description = ev.Description,
                location = ev.Location,
                start = new { date = ev.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                end = new { date = ev.EndDate.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
            });
        }

        return JsonSerializer.Serialize(new
        {
            summary = ev.Title,
            description = ev.Description,
            location = ev.Location,
            start = new { dateTime = $"{ev.StartDate:yyyy-MM-dd}T{ev.StartTime:HH:mm}:00", timeZone = ev.TimeZone },
            end = new { dateTime = $"{ev.EndDate:yyyy-MM-dd}T{ev.EndTime:HH:mm}:00", timeZone = ev.TimeZone },
        });
    }
}