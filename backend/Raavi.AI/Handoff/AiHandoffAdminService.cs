using Microsoft.EntityFrameworkCore;
using Raavi.AI.Persistence;
using Raavi.Application.Common;
using Raavi.Domain.Common;

namespace Raavi.AI.Handoff;

public sealed record ReorderHandoffProvidersRequest(IReadOnlyList<Guid> OrderedIds);

public sealed record UpsertHandoffProviderRequest(
    string Name,
    string DisplayName,
    string? Description,
    string BaseUrl,
    string? Icon,
    bool IsEnabled,
    int? SortOrder,
    bool IsDefault,
    HandoffOpenMode OpenMode);

public sealed class AiHandoffAdminService(AiDbContext db)
{
    private static readonly Error NotFound = new("handoff.provider_not_found", "Provider not found.", ErrorKind.NotFound);
    private static readonly Error Duplicate = new("handoff.provider_duplicate", "A provider with this name already exists.", ErrorKind.Conflict);

    public async Task<Result<HandoffProviderDto>> CreateAsync(UpsertHandoffProviderRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            var max = await db.HandoffProviders.MaxAsync(p => (int?)p.SortOrder, ct).ConfigureAwait(false) ?? 0;
            var row = AiHandoffProvider.Create(body.Name, body.DisplayName, body.Description, body.BaseUrl, body.Icon, body.IsEnabled, body.SortOrder ?? max + 1, body.IsDefault, body.OpenMode);
            db.HandoffProviders.Add(row);
            if (body.IsDefault)
            {
                await ClearOtherDefaultsAsync(row.Id, ct).ConfigureAwait(false);
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<HandoffProviderDto>.Success(Map(row));
        }
        catch (DomainException ex)
        {
            return Result<HandoffProviderDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateException)
        {
            return Result<HandoffProviderDto>.Failure(Duplicate);
        }
    }

    public async Task<Result<HandoffProviderDto>> UpdateAsync(Guid id, UpsertHandoffProviderRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var row = await db.HandoffProviders.FirstOrDefaultAsync(p => p.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<HandoffProviderDto>.Failure(NotFound);
        }

        try
        {
            row.Update(body.Name, body.DisplayName, body.Description, body.BaseUrl, body.Icon, body.IsEnabled, body.SortOrder ?? row.SortOrder, body.IsDefault, body.OpenMode);
            if (body.IsDefault)
            {
                await ClearOtherDefaultsAsync(row.Id, ct).ConfigureAwait(false);
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<HandoffProviderDto>.Success(Map(row));
        }
        catch (DomainException ex)
        {
            return Result<HandoffProviderDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateException)
        {
            return Result<HandoffProviderDto>.Failure(Duplicate);
        }
    }

    public async Task<Result<int>> ReorderAsync(ReorderHandoffProvidersRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var ids = body.OrderedIds ?? [];
        if (ids.Count == 0)
        {
            return Result<int>.Success(0);
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            return Result<int>.Failure(new Error("handoff.reorder_invalid", "Duplicate provider ids in order.", ErrorKind.Validation));
        }

        var rows = await db.HandoffProviders.Where(p => ids.Contains(p.Id)).ToListAsync(ct).ConfigureAwait(false);
        if (rows.Count != ids.Count)
        {
            return Result<int>.Failure(NotFound);
        }

        var map = rows.ToDictionary(p => p.Id);
        for (var i = 0; i < ids.Count; i++)
        {
            var row = map[ids[i]];
            row.Update(row.Name, row.DisplayName, row.Description, row.BaseUrl, row.Icon, row.IsEnabled, i + 1, row.IsDefault, row.OpenMode);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<int>.Success(ids.Count);
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct)
    {
        var row = await db.HandoffProviders.FirstOrDefaultAsync(p => p.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<bool>.Failure(NotFound);
        }

        db.HandoffProviders.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<bool>.Success(true);
    }

    private async Task ClearOtherDefaultsAsync(Guid keepId, CancellationToken ct)
    {
        await db.HandoffProviders.Where(p => p.Id != keepId && p.IsDefault).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), ct).ConfigureAwait(false);
    }

    private static HandoffProviderDto Map(AiHandoffProvider p) =>
        new(p.Id, p.Name, p.DisplayName, p.Description, p.BaseUrl, p.Icon, p.IsEnabled, p.SortOrder, p.IsDefault, p.OpenMode.ToString(), false);
}