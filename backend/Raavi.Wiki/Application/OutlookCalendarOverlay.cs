using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Calendar;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Microsoft 365 / Outlook calendar events overlay (read-only, per-user OAuth).</summary>
public sealed class OutlookCalendarOverlay(
    WikiDbContext db,
    WikiAuthorizer authz,
    PersonalCalendarService personalCalendar,
    IHttpClientFactory clients,
    IOptions<OutlookCalendarOptions> opts) : ICalendarOverlaySource
{
    public string Kind => "Outlook";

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
            .FirstOrDefaultAsync(l => l.UserId == current.UserId && l.Provider == "outlook", cancellationToken).ConfigureAwait(false);
        if (link is null)
        {
            return [];
        }

        var accessToken = await personalCalendar.GetValidAccessTokenAsync(current.UserId, "outlook", cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(accessToken))
        {
            return [];
        }

        try
        {
            var client = clients.CreateClient();
            var startIso = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z";
            var endIso = to.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z";
            var url = $"https://graph.microsoft.com/v1.0/me/calendarView" +
                      $"?startDateTime={Uri.EscapeDataString(startIso)}" +
                      $"&endDateTime={Uri.EscapeDataString(endIso)}" +
                      $"&$select=subject,start,end,isAllDay,location,webLink,showAs" +
                      $"&$top=100" +
                      $"&$orderby=start/dateTime";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Headers.Add("Prefer", $"outlook.timezone=\"UTC\"");

            using var resp = await client.SendAsync(req, cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return [];
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            if (!doc.RootElement.TryGetProperty("value", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var list = new List<CalendarOverlayOccurrence>();
            foreach (var item in items.EnumerateArray())
            {
                var subject = item.TryGetProperty("subject", out var s) ? s.GetString() ?? "Busy" : "Busy";
                var allDay = item.TryGetProperty("isAllDay", out var ad) && ad.GetBoolean();
                var webLink = item.TryGetProperty("webLink", out var wl) ? wl.GetString() : null;
                var showAs = item.TryGetProperty("showAs", out var sa) ? sa.GetString() : "busy";
                var freeBusyOnly = showAs == "free";
                var location = item.TryGetProperty("location", out var loc) && loc.TryGetProperty("displayName", out var dn) ? dn.GetString() : null;

                if (!item.TryGetProperty("start", out var startEl) || !item.TryGetProperty("end", out var endEl))
                {
                    continue;
                }

                var startStr = startEl.TryGetProperty("dateTime", out var sdt) ? sdt.GetString() : null;
                var endStr = endEl.TryGetProperty("dateTime", out var edt) ? edt.GetString() : null;
                if (string.IsNullOrEmpty(startStr))
                {
                    continue;
                }

                var startDate = startStr[..10];
                var startTime = allDay ? null : (startStr.Length >= 16 ? startStr[11..16] : null);
                var endDate = string.IsNullOrEmpty(endStr) ? startDate : endStr[..10];
                var endTime = allDay ? null : (endStr is { Length: >= 16 } ? endStr[11..16] : null);

                list.Add(new CalendarOverlayOccurrence(
                    "Outlook", $"outlook-{Guid.NewGuid():N}", subject, location, allDay,
                    startDate, startTime, endDate, endTime, "UTC", webLink, freeBusyOnly));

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
