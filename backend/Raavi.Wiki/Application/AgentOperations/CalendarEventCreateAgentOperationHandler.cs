using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Common;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class CalendarEventCreateAgentOperationHandler(CalendarService calendar, SpaceService spaces) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.CalendarEventCreate;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = CalendarAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var hasSpace = raw.TryGetProperty("spaceKey", out _);
        var hasCal = raw.TryGetProperty("calendarId", out _);
        if (hasSpace == hasCal)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "Provide exactly one of spaceKey or calendarId."));
        }

        var req = CalendarAgentOperationSupport.BuildCreateRequest(raw);
        if (!req.IsSuccess)
        {
            return Result<JsonElement>.Failure(req.Error!);
        }

        if (hasSpace)
        {
            var spaceKey = CalendarAgentOperationSupport.ParseSpaceKey(raw);
            if (!spaceKey.IsSuccess)
            {
                return Result<JsonElement>.Failure(spaceKey.Error!);
            }

            return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { spaceKey = spaceKey.Value, request = req.Value }));
        }

        var calendarId = CalendarAgentOperationSupport.ParseCalendarId(raw);
        if (!calendarId.IsSuccess)
        {
            return Result<JsonElement>.Failure(calendarId.Error!);
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { calendarId = calendarId.Value, request = req.Value }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var request = JsonSerializer.Deserialize<CalendarEventRequest>(arguments.GetProperty("request").GetRawText())!;
        if (arguments.TryGetProperty("spaceKey", out var sk) && sk.ValueKind == JsonValueKind.String)
        {
            var spaceKey = sk.GetString()!;
            var space = await spaces.LoadAsync(spaceKey, requireView: true, cancellationToken).ConfigureAwait(false);
            if (space is null)
            {
                return Result<AgentOperationPreview>.Failure(WikiErrors.SpaceNotFound);
            }

            if (!space.CanWrite(PermissionAction.Edit))
            {
                return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
            }

            var summary = $"Create calendar event \"{request.Title}\" in space {spaceKey}";
            return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, BuildPreview(spaceKey, null, request)));
        }

        var calendarId = arguments.GetProperty("calendarId").GetGuid();
        var canCreate = await calendar.EnsureCanCreateOnCalendarAsync(calendarId, cancellationToken).ConfigureAwait(false);
        if (!canCreate.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(canCreate.Error!);
        }

        var sum = $"Create calendar event \"{request.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(sum, BuildPreview(null, calendarId, request)));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var request = JsonSerializer.Deserialize<CalendarEventRequest>(arguments.GetProperty("request").GetRawText())!;
        if (arguments.TryGetProperty("spaceKey", out var sk) && sk.ValueKind == JsonValueKind.String)
        {
            var created = await calendar.CreateAsync(sk.GetString()!, request, cancellationToken).ConfigureAwait(false);
            return ToCommit(created);
        }

        var calendarId = arguments.GetProperty("calendarId").GetGuid();
        var onCal = await calendar.CreateOnCalendarAsync(calendarId, request, cancellationToken).ConfigureAwait(false);
        return ToCommit(onCal);
    }

    private static Result<AgentOperationCommitResult> ToCommit(Result<CalendarEventDto> created)
    {
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var e = created.Value;
        var result = JsonSerializer.SerializeToElement(new { eventId = e.Id, title = e.Title, spaceKey = e.SpaceKey, revision = e.Revision });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private static JsonElement BuildPreview(string? spaceKey, Guid? calendarId, CalendarEventRequest request) =>
        JsonSerializer.SerializeToElement(new
        {
            spaceKey,
            calendarId,
            title = request.Title,
            allDay = request.AllDay,
            startDate = request.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            startTime = request.StartTime,
            endDate = (request.EndDate ?? request.StartDate).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            endTime = request.EndTime,
            timeZone = request.TimeZone,
            type = request.Type,
            location = request.Location,
            attendeeCount = request.Attendees?.Count ?? 0,
        });
}