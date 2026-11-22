using Raavi.Domain.Common;

namespace Raavi.Identity.Domain;

/// <summary>
/// Personal Access Token (PAT) — a long-lived opaque Bearer token scoped to one tenant.
/// Only the SHA-256 hash is stored. The raw token is returned once at creation.
/// Global table (class G): looked up before tenant context is confirmed, like sessions.
/// </summary>
public sealed class PersonalAccessToken : Entity
{
    public const int MaxNameLength = 200;

    private PersonalAccessToken() { }

    public string TokenHash { get; private set; } = string.Empty;

    public Guid UserId { get; private set; }

    /// <summary>Tenant the token is scoped to.</summary>
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public bool IsActive(DateTimeOffset now) =>
        RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);

    public void RecordUse(DateTimeOffset now) => LastUsedAt = now;

    public void Revoke(DateTimeOffset now) => RevokedAt = now;

    public static PersonalAccessToken Create(
        string tokenHash,
        Guid userId,
        Guid tenantId,
        string name,
        DateTimeOffset? expiresAt,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > MaxNameLength)
        {
            throw new DomainException("pat.name_invalid", $"Token name is required (max {MaxNameLength} chars).");
        }

        return new PersonalAccessToken
        {
            TokenHash = tokenHash,
            UserId = userId,
            TenantId = tenantId,
            Name = name.Trim(),
            ExpiresAt = expiresAt,
            CreatedAt = now,
        };
    }
}
