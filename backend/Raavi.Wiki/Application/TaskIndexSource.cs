using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Active (non-archived) tasks for the smart-search index job.</summary>
public sealed class TaskIndexSource(WikiDbContext db) : ITaskIndexSource
{
    private const int MaxIndexTextLength = 1300;
    public async Task<IReadOnlyList<IndexableTaskVersion>> ListActiveAsync(int skip, int take, CancellationToken cancellationToken)
    {
        return await db.WorkTasks.AsNoTracking()
            .Where(t => t.ArchivedAt == null)
            .OrderBy(t => t.UpdatedAt)
            .ThenBy(t => t.Id)
            .Skip(skip)
            .Take(take)
            .Select(t => new IndexableTaskVersion(t.Id, t.SpaceId, t.Revision, t.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IndexableTask?> ReadAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var row = await (
            from t in db.WorkTasks.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on t.SpaceId equals s.Id
            where t.Id == taskId && t.ArchivedAt == null
            select new { t, s.Key })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        var display = TaskDisplayNumber.Format(row.t.Number);
        var title = row.t.Title;
        var notes = row.t.Notes ?? string.Empty;
        var body = string.IsNullOrWhiteSpace(notes) ? $"{display} {title}" : $"{display} {title}\n{notes}";
        if (body.Length > MaxIndexTextLength)
        {
            body = body[..MaxIndexTextLength];
        }

        return new IndexableTask(
            row.t.Id,
            row.t.SpaceId,
            row.t.Revision,
            display,
            title,
            row.Key,
            body,
            row.t.UpdatedAt);
    }
}