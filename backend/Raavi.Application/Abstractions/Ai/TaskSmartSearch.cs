namespace Raavi.Application.Abstractions.Ai;

/// <summary>Keyword task hits for smart search (filtered by task RBAC + visibility in the implementation).</summary>
public sealed record TaskSmartSearchHit(
    Guid TaskId,
    string DisplayNumber,
    string Title,
    string SpaceKey,
    string Snippet,
    double Score);

public interface ITaskSmartSearchSource
{
    Task<IReadOnlyList<TaskSmartSearchHit>> SearchAsync(string query, string? spaceKey, Guid? categoryId, int take, CancellationToken ct);
}