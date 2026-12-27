using System.Security.Cryptography;
using System.Text;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Time-limited link granting view (and optionally comment) on one published page (ADR-012).</summary>
public sealed class ContentShareLink : Entity, ITenantOwned
{
    public const int TokenHashLength = 64;

    private ContentShareLink() { }

    public Guid TenantId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public Guid ContentId { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public bool AllowComment { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static (ContentShareLink Link, string PlainToken) Create(Guid contentId, DateTimeOffset expiresAt, bool allowComment, Guid createdBy, DateTimeOffset now)
    {
        if (expiresAt <= now)
        {
            throw new DomainException("share.expires_invalid", "Expiry must be in the future.");
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var hash = TokenHashOf(token);
        var link = new ContentShareLink
        {
            ContentId = contentId,
            ExpiresAt = expiresAt,
            AllowComment = allowComment,
            CreatedBy = createdBy,
            CreatedAt = now,
            TokenHash = hash,
        };
        return (link, token);
    }

    public static string TokenHashOf(string plainToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainToken);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(plainToken)));
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}