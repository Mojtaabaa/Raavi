using Microsoft.EntityFrameworkCore;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TenantPathLinkRewriteDto(Guid Id, string Prefix, string BaseUrl, int SortOrder);

public sealed record UpsertTenantPathLinkRewriteRequest(string Prefix, string BaseUrl, int? SortOrder);

public sealed class TenantPathLinkRewriteService(WikiDbContext db)
{
    private static readonly Error NotFound = new("link_rewrite.not_found", "Rule not found.", ErrorKind.NotFound);

    public async Task<Result<IReadOnlyList<TenantPathLinkRewriteDto>>> ListAsync(CancellationToken ct)
    {
        var rows = await db.TenantPathLinkRewrites.AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Prefix)
            .Select(r => new TenantPathLinkRewriteDto(r.Id, r.Prefix, r.BaseUrl, r.SortOrder))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Result<IReadOnlyList<TenantPathLinkRewriteDto>>.Success(rows);
    }

    public async Task<Result<TenantPathLinkRewriteDto>> CreateAsync(UpsertTenantPathLinkRewriteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var maxOrder = await db.TenantPathLinkRewrites.MaxAsync(r => (int?)r.SortOrder, ct).ConfigureAwait(false) ?? 0;
            var row = TenantPathLinkRewrite.Create(request.Prefix, request.BaseUrl, request.SortOrder ?? maxOrder + 1);
            db.TenantPathLinkRewrites.Add(row);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TenantPathLinkRewriteDto>.Success(new TenantPathLinkRewriteDto(row.Id, row.Prefix, row.BaseUrl, row.SortOrder));
        }
        catch (Raavi.Domain.Common.DomainException ex)
        {
            return Result<TenantPathLinkRewriteDto>.Failure(new Error(ex.Code, ex.Message));
        }
    }

    public async Task<Result<TenantPathLinkRewriteDto>> UpdateAsync(Guid id, UpsertTenantPathLinkRewriteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await db.TenantPathLinkRewrites.FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<TenantPathLinkRewriteDto>.Failure(NotFound);
        }

        try
        {
            row.Update(request.Prefix, request.BaseUrl, request.SortOrder ?? row.SortOrder);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TenantPathLinkRewriteDto>.Success(new TenantPathLinkRewriteDto(row.Id, row.Prefix, row.BaseUrl, row.SortOrder));
        }
        catch (Raavi.Domain.Common.DomainException ex)
        {
            return Result<TenantPathLinkRewriteDto>.Failure(new Error(ex.Code, ex.Message));
        }
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct)
    {
        var row = await db.TenantPathLinkRewrites.FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<bool>.Failure(NotFound);
        }

        db.TenantPathLinkRewrites.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<bool>.Success(true);
    }
}