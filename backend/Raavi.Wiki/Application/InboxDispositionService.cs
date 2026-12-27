using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record InboxRowStateDto(DateTimeOffset? ArchivedAt, DateTimeOffset? SnoozeUntil);

public sealed record PatchInboxRowStateRequest(string RowKey, DateTimeOffset? ArchivedAt, DateTimeOffset? SnoozeUntil, bool Remove);

public sealed record MergeInboxStatesRequest(IReadOnlyDictionary<string, InboxRowStateDto>? States);

/// <summary>Server-backed unified inbox row archive/snooze (P1.02 v1.2).</summary>
public sealed class InboxDispositionService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public const int MaxRowsPerUser = 500;

    public async Task<IReadOnlyDictionary<string, InboxRowStateDto>> ListAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await db.InboxRowDispositions.AsNoTracking()
            .Where(r => r.UserId == me)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.ToDictionary(
            r => r.RowKey,
            r => new InboxRowStateDto(r.ArchivedAt, r.SnoozeUntil),
            StringComparer.Ordinal);
    }

    public async Task<Result<InboxRowStateDto>> PatchAsync(PatchInboxRowStateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Remove)
        {
            return await RemoveAsync(request.RowKey, ct).ConfigureAwait(false);
        }

        var key = InboxRowDisposition.NormalizeKey(request.RowKey);
        var me = current.UserId;
        var now = clock.UtcNow;
        if (request.ArchivedAt is null && request.SnoozeUntil is null)
        {
            return await RemoveAsync(key, ct).ConfigureAwait(false);
        }

        var row = await db.InboxRowDispositions.FirstOrDefaultAsync(r => r.UserId == me && r.RowKey == key, ct).ConfigureAwait(false);
        if (row is null)
        {
            var count = await db.InboxRowDispositions.CountAsync(r => r.UserId == me, ct).ConfigureAwait(false);
            if (count >= MaxRowsPerUser)
            {
                return Result<InboxRowStateDto>.Failure(new Error("inbox.state_limit", "Too many inbox rows are archived or snoozed.", ErrorKind.Conflict));
            }

            row = InboxRowDisposition.Create(me, key, request.ArchivedAt, request.SnoozeUntil, now);
            db.InboxRowDispositions.Add(row);
        }
        else
        {
            row.Apply(request.ArchivedAt, request.SnoozeUntil, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<InboxRowStateDto>.Success(new InboxRowStateDto(row.ArchivedAt, row.SnoozeUntil));
    }

    public async Task<Result<int>> MergeFromClientAsync(MergeInboxStatesRequest request, CancellationToken ct)
    {
        if (request.States is null || request.States.Count == 0)
        {
            return Result<int>.Success(0);
        }

        var me = current.UserId;
        var now = clock.UtcNow;
        var existing = await db.InboxRowDispositions.Where(r => r.UserId == me).ToListAsync(ct).ConfigureAwait(false);
        var byKey = existing.ToDictionary(r => r.RowKey, StringComparer.Ordinal);
        var added = 0;
        foreach (var (rowKey, dto) in request.States)
        {
            if (added + byKey.Count >= MaxRowsPerUser)
            {
                break;
            }

            string key;
            try
            {
                key = InboxRowDisposition.NormalizeKey(rowKey);
            }
            catch
            {
                continue;
            }

            if (dto.ArchivedAt is null && dto.SnoozeUntil is null)
            {
                continue;
            }

            if (byKey.TryGetValue(key, out var row))
            {
                row.Apply(dto.ArchivedAt, dto.SnoozeUntil, now);
            }
            else
            {
                row = InboxRowDisposition.Create(me, key, dto.ArchivedAt, dto.SnoozeUntil, now);
                db.InboxRowDispositions.Add(row);
                byKey[key] = row;
                added++;
            }
        }

        if (added > 0 || db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<int>.Success(added);
    }

    private async Task<Result<InboxRowStateDto>> RemoveAsync(string rowKey, CancellationToken ct)
    {
        var key = InboxRowDisposition.NormalizeKey(rowKey);
        var me = current.UserId;
        var row = await db.InboxRowDispositions.FirstOrDefaultAsync(r => r.UserId == me && r.RowKey == key, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<InboxRowStateDto>.Success(new InboxRowStateDto(null, null));
        }

        db.InboxRowDispositions.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<InboxRowStateDto>.Success(new InboxRowStateDto(null, null));
    }
}