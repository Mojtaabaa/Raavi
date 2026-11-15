using Raavi.Application.Common;

namespace Raavi.Application.Abstractions.Ai;

public sealed record TaskAiSummary(
    Guid Id,
    string Title,
    string Status,
    string Priority,
    string? DueDate,
    string? AssigneeName,
    string SpaceKey,
    string SpaceName,
    bool IsOverdue,
    string? WorkflowStatusName);

public sealed record TaskAiRisk(Guid TaskId, string Title, string SpaceKey, string Code, string Detail);

public sealed record TaskAiAssigneeCandidate(Guid UserId, string? Name, int OpenTaskCount, string Reason);

public sealed record TaskAiDraft(
    string Title,
    string? Notes,
    string Priority,
    string? DueDate,
    string? AssigneeName,
    Guid? ContentId,
    string? SourceCitation);

public sealed record TaskAiCreateInput(
    string Title,
    string? Notes,
    string? Priority,
    DateOnly? DueDate,
    Guid? AssigneeId,
    Guid? ContentId);

public sealed record CalendarEventNotes(
    Guid EventId,
    string Title,
    string Body,
    string? SpaceKey,
    Guid? LinkedPageId);

/// <summary>ACL-safe task rows for AI context (Stage F).</summary>
public interface ITaskAiContextReader
{
    Task<IReadOnlyList<TaskAiSummary>> ListAsync(string? spaceKey, int max, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaskAiRisk>> ListRisksAsync(string? spaceKey, int max, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaskAiAssigneeCandidate>> RecommendAssigneesAsync(Guid taskId, int max, CancellationToken cancellationToken);
}

public interface ITaskAiWriter
{
    Task<bool> CanCreateInSpaceAsync(string spaceKey, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateAsync(string spaceKey, TaskAiCreateInput input, CancellationToken cancellationToken);
}

public interface ICalendarEventNotesReader
{
    Task<CalendarEventNotes?> ReadAsync(Guid eventId, CancellationToken cancellationToken);
}