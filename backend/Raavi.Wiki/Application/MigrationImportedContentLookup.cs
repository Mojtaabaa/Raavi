using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Migration;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed class MigrationImportedContentLookup(WikiDbContext db) : IMigrationImportedContentLookup
{
    public async Task<Guid?> FindContentIdBySourceAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || string.IsNullOrWhiteSpace(sourceContentId))
        {
            return null;
        }

        return await db.Nodes.AsNoTracking()
            .Where(n => n.SourceSystem == sourceSystem && n.SourceId == sourceContentId && n.DeletedAt == null)
            .Select(n => (Guid?)n.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}