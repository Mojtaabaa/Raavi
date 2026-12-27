using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class CalendarEventCancelAgentOperationHandler(CalendarService calendar) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.CalendarEventCancel;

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

        DateOnly? occurrence = null;
        if (raw.TryGetProperty("occurrenceDate", out var od) && od.ValueKind == JsonValueKind.String
            && DateOnly.TryParse(od.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var occ))
        {
            occurrence = occ;
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new
        {
            eventId = eventId.Value,
            expectedRevision = loaded.Value.Revision,
            occurrenceDate = occurrence?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            title = loaded.Value.Title,
            spaceKey = loaded.Value.SpaceKey,
            isRecurring = loaded.Value.Recurrence is not null && !string.Equals(loaded.Value.Recurrence.Frequency, "None", StringComparison.OrdinalIgnoreCase),
        }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var eventId = arguments.GetProperty("eventId").GetGuid();
        var loaded = await calendar.GetAsync(eventId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(loaded.Error!);
        }

        if (!loaded.Value.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        if (loaded.Value.Revision != arguments.GetProperty("expectedRevision").GetInt32())
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var occurrenceDate = arguments.TryGetProperty("occurrenceDate", out var od) && od.ValueKind == JsonValueKind.String ? od.GetString() : null;
        var mode = occurrenceDate is not null ? "occurrence" : "delete";
        var preview = JsonSerializer.SerializeToElement(new
        {
            eventId,
            spaceKey = loaded.Value.SpaceKey,
            title = loaded.Value.Title,
            expectedRevision = loaded.Value.Revision,
            cancelMode = mode,
            occurrenceDate,
        });

        var summary = occurrenceDate is not null
            ? $"Cancel occurrence {occurrenceDate} of \"{loaded.Value.Title}\""
            : $"Delete calendar event \"{loaded.Value.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var eventId = arguments.GetProperty("eventId").GetGuid();
        if (arguments.TryGetProperty("occurrenceDate", out var od) && od.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(od.GetString()))
        {
            var date = DateOnly.Parse(od.GetString()!, CultureInfo.InvariantCulture);
            var excluded = await calendar.ExcludeAsync(eventId, date, cancellationToken).ConfigureAwait(false);
            if (!excluded.IsSuccess)
            {
                return Result<AgentOperationCommitResult>.Failure(excluded.Error!);
            }

            var e = excluded.Value;
            var result = JsonSerializer.SerializeToElement(new { eventId = e.Id, title = e.Title, revision = e.Revision, cancelledOccurrence = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
            return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
        }

        var deleted = await calendar.DeleteAsync(eventId, cancellationToken).ConfigureAwait(false);
        if (!deleted.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(deleted.Error!);
        }

        var payload = JsonSerializer.SerializeToElement(new { eventId, deleted = true });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(payload));
    }
}