using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record CalendarSubscriptionSweepArgs(int Version = 1);

/// <summary>
/// Fetches due iCalendar subscriptions and upserts events by VEVENT UID.
/// Runs as a tenant-scoped job every few minutes; processes up to 10 subscriptions per sweep.
/// </summary>
public sealed class CalendarSubscriptionJob(WikiDbContext db, IHttpClientFactory clients, IClock clock) : ITenantJob<CalendarSubscriptionSweepArgs>
{
    public const string RecurringJobId = "system:calendar-subscriptions";
    public const int MaxPerSweep = 10;
    public const int MaxEventsPerFeed = 500;

    public async Task ExecuteAsync(CalendarSubscriptionSweepArgs args, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var due = await db.IcsSubscriptions
            .Where(s => s.NextFetchAt <= now)
            .OrderBy(s => s.NextFetchAt)
            .Take(MaxPerSweep)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (due.Count == 0)
        {
            return;
        }

        foreach (var sub in due)
        {
            await ProcessAsync(sub, now, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task ProcessAsync(IcsSubscription sub, DateTimeOffset now, CancellationToken ct)
    {
        string icsText;
        try
        {
            var client = clients.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Get, sub.Url);
            req.Headers.TryAddWithoutValidation("Accept", "text/calendar,text/plain;q=0.9");
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                sub.RecordError($"HTTP {(int)resp.StatusCode}", now);
                return;
            }

            icsText = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            sub.RecordError(ex.Message, now);
            return;
        }

        try
        {
            var drafts = IcsReader.Parse(icsText);

            // Load existing subscription events for this calendar (by SourceUid).
            var existingByUid = await db.CalendarEvents
                .Where(e => e.CalendarId == sub.CalendarId && e.SourceUid != null)
                .ToDictionaryAsync(e => e.SourceUid!, ct)
                .ConfigureAwait(false);

            var calendar = await db.Calendars
                .FirstOrDefaultAsync(c => c.Id == sub.CalendarId, ct)
                .ConfigureAwait(false);
            if (calendar is null)
            {
                sub.RecordError("Calendar not found", now);
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var count = 0;
            foreach (var draft in drafts)
            {
                if (count >= MaxEventsPerFeed)
                {
                    break;
                }

                var uid = draft.Uid;
                if (string.IsNullOrEmpty(uid))
                {
                    // No UID — still import as one-off (won't be deduped on next refresh)
                    var newEv = CalendarEvent.Create(sub.CalendarId, calendar.SpaceId, draft.ToDetails(), calendar.OwnerUserId ?? calendar.CreatedBy, now);
                    db.CalendarEvents.Add(newEv);
                    count++;
                    continue;
                }

                seen.Add(uid);
                if (existingByUid.TryGetValue(uid, out var existing))
                {
                    existing.Update(draft.ToDetails(), calendar.OwnerUserId ?? calendar.CreatedBy, now);
                }
                else
                {
                    var newEv = CalendarEvent.Create(sub.CalendarId, calendar.SpaceId, draft.ToDetails(), calendar.OwnerUserId ?? calendar.CreatedBy, now);
                    newEv.SetSourceUid(uid);
                    db.CalendarEvents.Add(newEv);
                }

                count++;
            }

            // Remove events whose UID disappeared from the feed (they were deleted upstream).
            foreach (var (uid, ev) in existingByUid)
            {
                if (!seen.Contains(uid))
                {
                    db.CalendarEvents.Remove(ev);
                }
            }

            sub.RecordSuccess(now);
        }
        catch (Exception ex)
        {
            sub.RecordError(ex.Message, now);
        }
    }
}
