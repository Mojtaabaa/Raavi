using System.Data;
using Microsoft.EntityFrameworkCore;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed class TaskNumberService(WikiDbContext db)
{
    public async Task<int> AllocateAsync(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct).ConfigureAwait(false);
        var row = await db.TaskNumberSequences.FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (row is null)
        {
            row = TaskNumberSequence.CreateInitial();
            db.TaskNumberSequences.Add(row);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        var number = row.TakeNext();
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return number;
    }
}