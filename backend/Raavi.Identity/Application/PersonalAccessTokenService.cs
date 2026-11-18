using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Identity.Domain;
using Raavi.Identity.Persistence;

namespace Raavi.Identity.Application;

public sealed record PatDto(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt, DateTimeOffset? LastUsedAt);

/// <summary>Returned only once — the plaintext token is not stored.</summary>
public sealed record PatCreatedDto(Guid Id, string Name, string Token, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);

public sealed record CreatePatRequest(string? Name, DateTimeOffset? ExpiresAt);

public sealed class PersonalAccessTokenService(
    IdentityDbContext db,
    ICurrentUser current,
    ITenantContext tenantContext,
    IClock clock)
{
    private static readonly Error NotInTenant = new("pat.not_in_tenant", "Must be authenticated on a tenant host.", ErrorKind.Forbidden);

    public async Task<Result<IReadOnlyList<PatDto>>> ListAsync(CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            return Result<IReadOnlyList<PatDto>>.Failure(NotInTenant);
        }

        var userId = current.UserId;
        var tenantId = tenantContext.Tenant.TenantId;
        var rows = await db.PersonalAccessTokens
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.TenantId == tenantId && p.RevokedAt == null)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PatDto(p.Id, p.Name, p.CreatedAt, p.ExpiresAt, p.LastUsedAt))
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<PatDto>>.Success(rows);
    }

    public async Task<Result<PatCreatedDto>> CreateAsync(CreatePatRequest req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);
        if (!tenantContext.IsResolved)
        {
            return Result<PatCreatedDto>.Failure(NotInTenant);
        }

        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > PersonalAccessToken.MaxNameLength)
        {
            return Result<PatCreatedDto>.Failure(new Error("pat.name_invalid", $"Token name is required (max {PersonalAccessToken.MaxNameLength} chars).", ErrorKind.Validation));
        }

        var now = clock.UtcNow;
        var raw = GenerateToken();
        var hash = Hash(raw);
        var pat = PersonalAccessToken.Create(hash, current.UserId, tenantContext.Tenant.TenantId, req.Name.Trim(), req.ExpiresAt, now);
        db.PersonalAccessTokens.Add(pat);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return Result<PatCreatedDto>.Success(new PatCreatedDto(pat.Id, pat.Name, raw, pat.CreatedAt, pat.ExpiresAt));
    }

    public async Task<Result> RevokeAsync(Guid id, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            return Result.Failure(NotInTenant);
        }

        var userId = current.UserId;
        var tenantId = tenantContext.Tenant.TenantId;
        var pat = await db.PersonalAccessTokens
            .FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId && p.TenantId == tenantId, ct)
            .ConfigureAwait(false);

        if (pat is null)
        {
            return Result.Failure(new Error("pat.not_found", "Token not found.", ErrorKind.NotFound));
        }

        pat.Revoke(clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    private static string GenerateToken()
    {
        // raavi_<32 random bytes as base62-ish> → ~44 chars; unique prefix makes secrets scannable
        var bytes = RandomNumberGenerator.GetBytes(32);
        return "raavi_" + Convert.ToBase64String(bytes).Replace('+', 'A').Replace('/', 'B').TrimEnd('=');
    }

    private static string Hash(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
}
