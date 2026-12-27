using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Calendar;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Google Calendar events overlay (read-only, per-user OAuth).</summary>
public sealed class GoogleCalendarOverlay(
    WikiDbContext db,
    WikiAuthorizer authz,
    PersonalCalendarService personalCalendar,
    IHttpClientFactory clients,
    IOptions<GoogleCalendarOptions> opts) : ICalendarOverlaySource
{
    public string Kind => "Google";

    public async Task<IReadOnlyList<CalendarOverlayOccurrence>> GetOccurrencesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (!opts.Value.Enabled)
        {
            return [];
        }

        var current = await authz.PrincipalAsync(cancellationToken).ConfigureAwait(false);
        if (!current.IsActiveMember)
        {
            return [];
        }

        var link = await db.PersonalCalendarLinks.AsNoTracking()
            .FirstOrDefaultAsync(l => l.UserId == current.UserId && l.Provider == "google", cancellationToken).ConfigureAwait(false);
        if (link is null)
        {
            return [];
        }

        var accessToken = await personalCalendar.GetValidAccessTokenAsync(current.UserId, "google", cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(accessToken))
        {
            return [];
        }

        try
        {
            var client = clients.CreateClient();
            var timeMin = Uri.EscapeDataString(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z");
            var timeMax = Uri.EscapeDataString(to.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z");
            var url = $"https://www.googleapis.com/calendar/v3/calendars/primary/events" +
                      $"?timeMin={timeMin}&timeMax={timeMax}" +
                      $"&singleEvents=true&orderBy=startTime&maxResults=100" +
                      $"&fields=items(id,summary,start,end,location,htmlLink,transparency)";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var resp = await client.SendAsync(req, cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return [];
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var list = new List<CalendarOverlayOccurrence>();
            foreach (var item in items.EnumerateArray())
            {
                var summary = item.TryGetProperty("summary", out var s) ? s.GetString() ?? "Busy" : "Busy";
                var htmlLink = item.TryGetProperty("htmlLink", out var hl) ? hl.GetString() : null;
                var location = item.TryGetProperty("location", out var loc) ? loc.GetString() : null;
                var transparency = item.TryGetProperty("transparency", out var tr) ? tr.GetString() : "opaque";
                var freeBusyOnly = transparency == "transparent";

                if (!item.TryGetProperty("start", out var startEl) || !item.TryGetProperty("end", out var endEl))
                {
                    continue;
                }

                // All-day events use "date"; timed events use "dateTime"
                var allDay = startEl.TryGetProperty("date", out var startDate);
                string startDateStr, startTimeStr, endDateStr, endTimeStr;

                if (allDay)
                {
                    startDateStr = startDate.GetString() ?? string.Empty;
                    startTimeStr = string.Empty;
                    endDateStr = endEl.TryGetProperty("date", out var ed) ? ed.GetString() ?? startDateStr : startDateStr;
                    endTimeStr = string.Empty;
                }
                else
                {
                    var sdt = startEl.TryGetProperty("dateTime", out var sdtEl) ? sdtEl.GetString() : null;
                    var edt = endEl.TryGetProperty("dateTime", out var edtEl) ? edtEl.GetString() : null;
                    if (string.IsNullOrEmpty(sdt))
                    {
                        continue;
                    }
                    startDateStr = sdt[..10];
                    startTimeStr = sdt.Length >= 16 ? sdt[11..16] : string.Empty;
                    endDateStr = string.IsNullOrEmpty(edt) ? startDateStr : edt[..10];
                    endTimeStr = edt is { Length: >= 16 } ? edt[11..16] : string.Empty;
                }

                if (string.IsNullOrEmpty(startDateStr))
                {
                    continue;
                }

                list.Add(new CalendarOverlayOccurrence(
                    "Google", $"google-{Guid.NewGuid():N}", summary, location, allDay,
                    startDateStr, string.IsNullOrEmpty(startTimeStr) ? null : startTimeStr,
                    endDateStr, string.IsNullOrEmpty(endTimeStr) ? null : endTimeStr,
                    "UTC", htmlLink, freeBusyOnly));

                if (list.Count >= 200)
                {
                    break;
                }
            }

            return list;
        }
        catch (HttpRequestException) { return []; }
        catch (JsonException) { return []; }
    }
}
