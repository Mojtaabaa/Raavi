using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Integrations.Persistence;

namespace Raavi.Integrations.Connectors;

public sealed class TaskExternalListReader(IntegrationsDbContext db) : ITaskExternalListReader
{
    private const int MaxRows = 500;

    public async Task<IReadOnlyList<TaskExternalInboxRow>> ListForSpaceAsync(Guid spaceId, CancellationToken ct)
    {
        var links = await db.TaskIssueLinks.AsNoTracking()
            .Where(l => l.SpaceId == spaceId && l.StatusFlag == PageIssueLinkStatus.Active)
            .OrderByDescending(l => l.CreatedAt)
            .Take(MaxRows)
            .ToListAsync(ct).ConfigureAwait(false);
        return await ToRowsAsync(links, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<TaskExternalInboxRow>> ListForTaskIdsAsync(IReadOnlyList<Guid> taskIds, CancellationToken ct)
    {
        if (taskIds.Count == 0)
        {
            return [];
        }

        var links = await db.TaskIssueLinks.AsNoTracking()
            .Where(l => taskIds.Contains(l.TaskId) && l.StatusFlag == PageIssueLinkStatus.Active)
            .OrderByDescending(l => l.CreatedAt)
            .Take(MaxRows)
            .ToListAsync(ct).ConfigureAwait(false);
        return await ToRowsAsync(links, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<TaskExternalInboxRow>> ToRowsAsync(List<TaskIssueLink> links, CancellationToken ct)
    {
        if (links.Count == 0)
        {
            return [];
        }

        var connectorIds = links.Select(l => l.ConnectorId).Distinct().ToList();
        var names = await db.IssueConnectors.AsNoTracking()
            .Where(c => connectorIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct).ConfigureAwait(false);
        return links.ConvertAll(l => new TaskExternalInboxRow(
            l.Id, l.TaskId, l.SpaceId, l.IssueKey, l.Summary, l.Status, l.IssueUrl,
            names.GetValueOrDefault(l.ConnectorId, string.Empty), l.CreatedAt));
    }
}