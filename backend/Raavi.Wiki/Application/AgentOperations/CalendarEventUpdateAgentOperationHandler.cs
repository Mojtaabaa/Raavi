using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class CalendarEventUpdateAgentOperationHandler(CalendarService calendar) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.CalendarEventUpdate;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = CalendarAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var eventId = CalendarAgentOperationSupport.ParseEventId(raw);
        if (!eventId.IsSuccess)
        {
            return Result<JsonElement>.Failure(eventId.Error!);
        }

        var loaded = await calendar.GetAsync(eventId.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<JsonElement>.Failure(loaded.Error!);
        }

        if (!loaded.Value.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var merged = CalendarAgentOperationSupport.MergeForUpdate(loaded.Value, raw);
        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new
        {
            eventId = eventId.Value,
            expectedRevision = loaded.Value.Revision,
            request = merged,
        }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var eventId = arguments.GetProperty("eventId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        var loaded = await calendar.GetAsync(eventId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(loaded.Error!);
        }

        var current = loaded.Value;
        if (!current.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        if (current.Revision != expected)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var proposed = JsonSerializer.Deserialize<CalendarEventRequest>(arguments.GetProperty("request").GetRawText())!;
        var preview = JsonSerializer.SerializeToElement(new
        {
            eventId,
            spaceKey = current.SpaceKey,
            expectedRevision = expected,
            title = FieldDiff(current.Title, proposed.Title),
            startDate = FieldDiff(current.StartDate, proposed.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            location = FieldDiff(current.Location, proposed.Location),
            type = FieldDiff(current.Type, proposed.Type),
            attendeeCount = proposed.Attendees?.Count,
        });

        var summary = $"Update calendar event \"{current.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var eventId = arguments.GetProperty("eventId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        var request = JsonSerializer.Deserialize<CalendarEventRequest>(arguments.GetProperty("request").GetRawText())!;
        var updated = await calendar.UpdateAsync(eventId, expected, request, cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var e = updated.Value;
        var result = JsonSerializer.SerializeToElement(new { eventId = e.Id, title = e.Title, revision = e.Revision, spaceKey = e.SpaceKey });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private static object FieldDiff<T>(T? before, T? after) => new { before, after };
}