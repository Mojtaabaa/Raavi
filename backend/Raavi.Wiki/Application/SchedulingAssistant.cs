using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record SchedulingRequest(Guid[] AttendeeIds, int DurationMinutes, DateOnly WindowFrom, DateOnly WindowTo);

public sealed record TimeSlot(DateTimeOffset From, DateTimeOffset To);

public sealed record SchedulingResult(IReadOnlyList<TimeSlot> Slots);

/// <summary>
/// Finds common free-time slots for a set of attendees within a date window.
/// Considers timed CalendarEvents in the tenant (excluding free-busy-only overlay events).
/// Returns up to 10 consecutive slots that accommodate all attendees.
/// </summary>
public sealed class SchedulingAssistant(WikiDbContext db, WikiAuthorizer authz)
{
    public const int MaxSlots = 10;
    public const int MaxWindowDays = 60;
    public const int WorkDayStartHour = 8;
    public const int WorkDayEndHour = 18;

    public async Task<Result<SchedulingResult>> FindSlotsAsync(SchedulingRequest req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);
        if (req.DurationMinutes < 15 || req.DurationMinutes > 480)
        {
            return Result<SchedulingResult>.Failure(new Error("scheduling.duration_invalid", "Duration must be between 15 and 480 minutes.", ErrorKind.Validation));
        }

        if (req.WindowFrom > req.WindowTo || req.WindowTo.DayNumber - req.WindowFrom.DayNumber > MaxWindowDays)
        {
            return Result<SchedulingResult>.Failure(new Error("scheduling.window_invalid", $"Window must be a valid range of at most {MaxWindowDays} days.", ErrorKind.Validation));
        }

        if (req.AttendeeIds.Length == 0 || req.AttendeeIds.Length > 20)
        {
            return Result<SchedulingResult>.Failure(new Error("scheduling.attendees_invalid", "Provide 1–20 attendees.", ErrorKind.Validation));
        }

        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return Result<SchedulingResult>.Failure(new Error("scheduling.unauthorized", "Active membership required.", ErrorKind.Forbidden));
        }

        // Collect all timed events for the attendees across their calendars.
        var calendarIds = await db.Calendars.AsNoTracking()
            .Where(c => c.OwnerUserId != null && req.AttendeeIds.Contains(c.OwnerUserId.Value) && c.ArchivedAt == null)
            .Select(c => c.Id)
            .ToListAsync(ct).ConfigureAwait(false);

        var attendeeEventIds = await db.CalendarEventAttendees.AsNoTracking()
            .Where(a => req.AttendeeIds.Contains(a.UserId))
            .Select(a => a.EventId)
            .Distinct()
            .ToListAsync(ct).ConfigureAwait(false);

        var events = await db.CalendarEvents.AsNoTracking()
            .Where(e => !e.IsAllDay
                && e.StartDate <= req.WindowTo && e.EndDate >= req.WindowFrom
                && (calendarIds.Contains(e.CalendarId) || attendeeEventIds.Contains(e.Id)))
            .ToListAsync(ct).ConfigureAwait(false);

        // Build busy intervals in UTC.
        var busy = new List<(DateTimeOffset Start, DateTimeOffset End)>();
        foreach (var ev in events)
        {
            foreach (var start in RecurrenceExpander.StartDates(ev.StartDate, ev.Rule, req.WindowFrom, req.WindowTo))
            {
                if (ev.ExcludedDates.Contains(start))
                {
                    continue;
                }

                var startUtc = CalendarService.ToUtc(start, ev.StartTime ?? TimeOnly.MinValue, ev.TimeZone);
                var endLocal = ev.EndDate == ev.StartDate ? start : DateOnly.FromDateTime(start.ToDateTime(TimeOnly.MinValue).AddDays(ev.EndDate.DayNumber - ev.StartDate.DayNumber));
                var endUtc = CalendarService.ToUtc(endLocal, ev.EndTime ?? ev.StartTime?.AddMinutes(30) ?? TimeOnly.MinValue, ev.TimeZone);
                if (endUtc <= startUtc)
                {
                    endUtc = startUtc.AddMinutes(30);
                }

                busy.Add((startUtc, endUtc));
            }
        }

        busy.Sort((a, b) => a.Start.CompareTo(b.Start));

        var slots = new List<TimeSlot>();
        var duration = TimeSpan.FromMinutes(req.DurationMinutes);
        var cursor = new DateTimeOffset(req.WindowFrom.ToDateTime(new TimeOnly(WorkDayStartHour, 0)), TimeSpan.Zero);
        var windowEnd = new DateTimeOffset(req.WindowTo.ToDateTime(new TimeOnly(WorkDayEndHour, 0)), TimeSpan.Zero);

        while (cursor < windowEnd && slots.Count < MaxSlots)
        {
            var dayEnd = new DateTimeOffset(DateOnly.FromDateTime(cursor.UtcDateTime).ToDateTime(new TimeOnly(WorkDayEndHour, 0)), TimeSpan.Zero);
            var slotEnd = cursor + duration;

            if (slotEnd > dayEnd)
            {
                // Advance to next workday 08:00
                var next = DateOnly.FromDateTime(cursor.UtcDateTime).AddDays(1);
                cursor = new DateTimeOffset(next.ToDateTime(new TimeOnly(WorkDayStartHour, 0)), TimeSpan.Zero);
                continue;
            }

            // Check if [cursor, slotEnd] overlaps any busy interval.
            var overlap = busy.Any(b => b.Start < slotEnd && b.End > cursor);
            if (!overlap)
            {
                slots.Add(new TimeSlot(cursor, slotEnd));
                cursor = slotEnd;
            }
            else
            {
                // Skip past the conflicting busy interval.
                var blocking = busy.Where(b => b.Start < slotEnd && b.End > cursor).OrderBy(b => b.End).Last();
                cursor = blocking.End;
            }
        }

        return Result<SchedulingResult>.Success(new SchedulingResult(slots));
    }
}
