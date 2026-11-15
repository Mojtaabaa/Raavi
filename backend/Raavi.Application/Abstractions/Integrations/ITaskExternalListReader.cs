namespace Raavi.Application.Abstractions.Integrations;

/// <summary>Active task↔Jira links for unified task inbox (Stage D5). Implemented by Integrations.</summary>
public sealed record TaskExternalInboxRow(
    Guid LinkId,
    Guid TaskId,
    Guid SpaceId,
    string IssueKey,
    string? Summary,
    string? Status,
    string? IssueUrl,
    string ConnectorName,
    DateTimeOffset LinkedAt);

public interface ITaskExternalListReader
{
    Task<IReadOnlyList<TaskExternalInboxRow>> ListForSpaceAsync(Guid spaceId, CancellationToken ct);

    Task<IReadOnlyList<TaskExternalInboxRow>> ListForTaskIdsAsync(IReadOnlyList<Guid> taskIds, CancellationToken ct);
}