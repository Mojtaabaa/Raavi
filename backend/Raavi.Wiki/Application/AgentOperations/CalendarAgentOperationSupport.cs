using System.Globalization;
using System.Text.Json;
using Raavi.Application.Common;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Application.AgentOperations;

internal static class CalendarAgentOperationSupport
{
    internal static Result<JsonElement> RequireObject(JsonElement raw) =>
        raw.ValueKind != JsonValueKind.Object
            ? Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."))
            : Result<JsonElement>.Success(raw);

    internal static Result<Guid> ParseEventId(JsonElement raw)
    {
        if (!raw.TryGetProperty("eventId", out var idEl) || idEl.ValueKind != JsonValueKind.String || !Guid.TryParse(idEl.GetString(), out var eventId))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", "eventId must be a UUID."));
        }

        return Result<Guid>.Success(eventId);
    }

    internal static Result<string> ParseSpaceKey(JsonElement raw)
    {
        if (!raw.TryGetProperty("spaceKey", out var sk) || sk.ValueKind != JsonValueKind.String)
        {
            return Result<string>.Failure(new Error("agent.args_invalid", "spaceKey is required."));
        }

        var key = Domain.Space.NormalizeKey(sk.GetString());
        if (key.Length is 0 or > 64)
        {
            return Result<string>.Failure(new Error("agent.args_invalid", "spaceKey is not valid."));
        }

        return Result<string>.Success(key);
    }

    internal static Result<Guid> ParseCalendarId(JsonElement raw)
    {
        if (!raw.TryGetProperty("calendarId", out var el) || el.ValueKind != JsonValueKind.String || !Guid.TryParse(el.GetString(), out var id))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", "calendarId must be a UUID."));
        }

        return Result<Guid>.Success(id);
    }

    internal static Result<DateOnly> ParseRequiredDate(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String || !DateOnly.TryParse(el.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            return Result<DateOnly>.Failure(new Error("agent.args_invalid", $"{name} must be an ISO date (yyyy-MM-dd)."));
        }

        return Result<DateOnly>.Success(d);
    }

    internal static DateOnly? ParseOptionalDate(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return el.ValueKind == JsonValueKind.String && DateOnly.TryParse(el.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }

    internal static string? TrimTitle(JsonElement raw, int max)
    {
        if (!raw.TryGetProperty("title", out var t) || t.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var title = (t.GetString() ?? string.Empty).Trim();
        return title.Length == 0 || title.Length > max ? null : title;
    }

    internal static string? OptionalString(JsonElement raw, string name, int max)
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (el.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var s = el.GetString();
        return s is null || s.Length > max ? null : s;
    }

    internal static RecurrenceRequest? ParseRecurrence(JsonElement raw)
    {
        if (!raw.TryGetProperty("recurrence", out var rec) || rec.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (rec.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? frequency = rec.TryGetProperty("frequency", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
        int? interval = rec.TryGetProperty("interval", out var i) && i.TryGetInt32(out var iv) ? iv : null;
        int[]? weekDays = null;
        if (rec.TryGetProperty("weekDays", out var wd) && wd.ValueKind == JsonValueKind.Array)
        {
            weekDays = wd.EnumerateArray().Select(e => e.GetInt32()).ToArray();
        }

        string? calendar = rec.TryGetProperty("calendar", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
        DateOnly? until = null;
        if (rec.TryGetProperty("until", out var u) && u.ValueKind == JsonValueKind.String && DateOnly.TryParse(u.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var ud))
        {
            until = ud;
        }

        int? count = rec.TryGetProperty("count", out var cnt) && cnt.TryGetInt32(out var cv) ? cv : null;
        int? monthWeek = rec.TryGetProperty("monthWeek", out var mw) && mw.TryGetInt32(out var mwv) ? mwv : null;
        return new RecurrenceRequest(frequency, interval, weekDays, calendar, until, count, monthWeek);
    }

    internal static IReadOnlyList<CalendarAttendeeInput>? ParseAttendees(JsonElement raw)
    {
        if (!raw.TryGetProperty("attendees", out var arr) || arr.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (arr.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var list = new List<CalendarAttendeeInput>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            Guid? userId = null;
            if (item.TryGetProperty("userId", out var u) && u.ValueKind == JsonValueKind.String && Guid.TryParse(u.GetString(), out var uid))
            {
                userId = uid;
            }

            bool? optional = item.TryGetProperty("optional", out var o) && o.ValueKind is JsonValueKind.True or JsonValueKind.False ? o.GetBoolean() : null;
            list.Add(new CalendarAttendeeInput(userId, optional));
        }

        return list;
    }

    internal static Result<CalendarEventRequest> BuildCreateRequest(JsonElement raw)
    {
        var title = TrimTitle(raw, Domain.CalendarEvent.MaxTitleLength);
        if (title is null)
        {
            return Result<CalendarEventRequest>.Failure(new Error("agent.args_invalid", "title must be 1–200 characters."));
        }

        var startParsed = ParseRequiredDate(raw, "startDate");
        if (!startParsed.IsSuccess)
        {
            return Result<CalendarEventRequest>.Failure(startParsed.Error!);
        }

        var startDate = startParsed.Value;
        var allDay = raw.TryGetProperty("allDay", out var ad) && ad.ValueKind == JsonValueKind.True;
        var startTime = OptionalString(raw, "startTime", 16);
        var endDate = ParseOptionalDate(raw, "endDate") ?? startDate;
        var endTime = OptionalString(raw, "endTime", 16);
        var timeZone = OptionalString(raw, "timeZone", 64) ?? "UTC";
        var type = OptionalString(raw, "type", 64);
        var status = OptionalString(raw, "status", 32);
        var priority = OptionalString(raw, "priority", 32);
        var color = OptionalString(raw, "color", 32);
        var onlineUrl = OptionalString(raw, "onlineUrl", 500);
        bool? isPrivate = raw.TryGetProperty("isPrivate", out var ip) && ip.ValueKind is JsonValueKind.True or JsonValueKind.False ? ip.GetBoolean() : null;
        var recurrence = ParseRecurrence(raw);
        var attendees = ParseAttendees(raw);
        var linkedPageId = ParseOptionalUuid(raw, "linkedPageId");
        var linkedWhiteboardId = ParseOptionalUuid(raw, "linkedWhiteboardId");

        if (!allDay && (startTime is null || endTime is null))
        {
            return Result<CalendarEventRequest>.Failure(new Error("agent.args_invalid", "startTime and endTime are required when allDay is false."));
        }

        return Result<CalendarEventRequest>.Success(new CalendarEventRequest(
            title,
            OptionalString(raw, "description", Domain.CalendarEvent.MaxDescriptionLength),
            OptionalString(raw, "location", Domain.CalendarEvent.MaxLocationLength),
            allDay,
            startDate,
            startTime,
            endDate,
            endTime,
            timeZone,
            recurrence,
            type,
            status,
            priority,
            color,
            onlineUrl,
            isPrivate,
            null,
            null,
            null,
            attendees,
            linkedPageId,
            linkedWhiteboardId));
    }

    internal static CalendarEventRequest FromDto(CalendarEventDto dto)
    {
        RecurrenceRequest? recurrence = null;
        if (dto.Recurrence is not null)
        {
            recurrence = new RecurrenceRequest(
                dto.Recurrence.Frequency,
                dto.Recurrence.Interval,
                dto.Recurrence.WeekDays,
                dto.Recurrence.Calendar,
                string.IsNullOrWhiteSpace(dto.Recurrence.Until) ? null : DateOnly.Parse(dto.Recurrence.Until, CultureInfo.InvariantCulture),
                dto.Recurrence.Count,
                dto.Recurrence.MonthWeek);
        }

        var attendees = dto.Attendees.Count == 0
            ? null
            : (IReadOnlyList<CalendarAttendeeInput>?)dto.Attendees.Select(a => new CalendarAttendeeInput(a.UserId, a.Optional)).ToList();

        return new CalendarEventRequest(
            dto.Title,
            dto.Description,
            dto.Location,
            dto.AllDay,
            DateOnly.Parse(dto.StartDate, CultureInfo.InvariantCulture),
            dto.StartTime,
            DateOnly.Parse(dto.EndDate, CultureInfo.InvariantCulture),
            dto.EndTime,
            dto.TimeZone,
            recurrence,
            dto.Type,
            dto.Status,
            dto.Priority,
            dto.Color,
            dto.OnlineUrl,
            dto.IsPrivate,
            null,
            null,
            null,
            attendees,
            dto.LinkedPageId,
            dto.LinkedWhiteboardId);
    }

    internal static CalendarEventRequest MergeForUpdate(CalendarEventDto current, JsonElement raw)
    {
        var baseReq = FromDto(current);
        var title = raw.TryGetProperty("title", out _) ? TrimTitle(raw, Domain.CalendarEvent.MaxTitleLength) ?? current.Title : current.Title;
        var description = raw.TryGetProperty("description", out var d) ? d.ValueKind == JsonValueKind.Null ? null : d.GetString() : current.Description;
        var location = raw.TryGetProperty("location", out var l) ? l.ValueKind == JsonValueKind.Null ? null : l.GetString() : current.Location;
        var allDay = raw.TryGetProperty("allDay", out var ad) && ad.ValueKind is JsonValueKind.True or JsonValueKind.False ? ad.GetBoolean() : current.AllDay;
        var startDate = raw.TryGetProperty("startDate", out var sd) && sd.ValueKind == JsonValueKind.String && DateOnly.TryParse(sd.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var sdt)
            ? sdt
            : DateOnly.Parse(current.StartDate, CultureInfo.InvariantCulture);
        var startTime = raw.TryGetProperty("startTime", out var st) ? st.ValueKind == JsonValueKind.Null ? null : st.GetString() : current.StartTime;
        var endDate = raw.TryGetProperty("endDate", out var ed) && ed.ValueKind == JsonValueKind.String && DateOnly.TryParse(ed.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var edt)
            ? edt
            : DateOnly.Parse(current.EndDate, CultureInfo.InvariantCulture);
        var endTime = raw.TryGetProperty("endTime", out var et) ? et.ValueKind == JsonValueKind.Null ? null : et.GetString() : current.EndTime;
        var timeZone = raw.TryGetProperty("timeZone", out var tz) && tz.ValueKind == JsonValueKind.String ? tz.GetString() : current.TimeZone;
        var recurrence = raw.TryGetProperty("recurrence", out _) ? ParseRecurrence(raw) : baseReq.Recurrence;
        var type = raw.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String ? ty.GetString() : current.Type;
        var status = raw.TryGetProperty("status", out var stt) && stt.ValueKind == JsonValueKind.String ? stt.GetString() : current.Status;
        var priority = raw.TryGetProperty("priority", out var pr) && pr.ValueKind == JsonValueKind.String ? pr.GetString() : current.Priority;
        var color = raw.TryGetProperty("color", out var co) ? co.ValueKind == JsonValueKind.Null ? null : co.GetString() : current.Color;
        var onlineUrl = raw.TryGetProperty("onlineUrl", out var ou) ? ou.ValueKind == JsonValueKind.Null ? null : ou.GetString() : current.OnlineUrl;
        bool? isPrivate = raw.TryGetProperty("isPrivate", out var ip) && ip.ValueKind is JsonValueKind.True or JsonValueKind.False ? ip.GetBoolean() : current.IsPrivate;
        var attendees = raw.TryGetProperty("attendees", out _) ? ParseAttendees(raw) : baseReq.Attendees;
        var linkedPageId = raw.TryGetProperty("linkedPageId", out _) ? ParseOptionalUuid(raw, "linkedPageId") : current.LinkedPageId;
        var linkedWhiteboardId = raw.TryGetProperty("linkedWhiteboardId", out _) ? ParseOptionalUuid(raw, "linkedWhiteboardId") : current.LinkedWhiteboardId;
        string? editScope = raw.TryGetProperty("editScope", out var es) && es.ValueKind == JsonValueKind.String ? es.GetString() : null;
        DateOnly? occurrenceDate = raw.TryGetProperty("occurrenceDate", out _) ? ParseOptionalDate(raw, "occurrenceDate") : null;

        return new CalendarEventRequest(
            title, description, location, allDay, startDate, startTime, endDate, endTime, timeZone, recurrence,
            type, status, priority, color, onlineUrl, isPrivate, editScope, occurrenceDate, null, attendees, linkedPageId, linkedWhiteboardId);
    }

    private static Guid? ParseOptionalUuid(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return el.ValueKind == JsonValueKind.String && Guid.TryParse(el.GetString(), out var id) ? id : null;
    }
}