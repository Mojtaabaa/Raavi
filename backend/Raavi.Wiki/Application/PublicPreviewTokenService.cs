using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Configuration;

namespace Raavi.Wiki.Application;

public sealed record PublicPreviewPayload(Guid TenantId, Guid ContentId, Guid ActorId, DateTimeOffset ExpiresAt);

/// <summary>Short-lived preview tokens for administrators (ADR-058 Phase E).</summary>
public sealed class PublicPreviewTokenService(ITenantContext tenant, IClock clock, IOptions<PublicDocumentationOptions> options)
{
    public string Mint(PublicPreviewPayload payload)
    {
        var exp = payload.ExpiresAt.ToUnixTimeSeconds();
        var body = string.Create(CultureInfo.InvariantCulture, $"v1|preview|{payload.TenantId:N}|{payload.ContentId:N}|{payload.ActorId:N}|{exp}");
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        return $"{Base64Url(bodyBytes)}.{Base64Url(HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningKey), bodyBytes))}";
    }

    public Result<PublicPreviewPayload> Validate(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        var dot = token.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot >= token.Length - 1)
        {
            return Result<PublicPreviewPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        byte[] payloadBytes;
        byte[] sigBytes;
        try
        {
            payloadBytes = Base64UrlDecode(token[..dot]);
            sigBytes = Base64UrlDecode(token[(dot + 1)..]);
        }
        catch (FormatException)
        {
            return Result<PublicPreviewPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningKey), payloadBytes);
        if (!CryptographicOperations.FixedTimeEquals(expected, sigBytes))
        {
            return Result<PublicPreviewPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var text = Encoding.UTF8.GetString(payloadBytes);
        var parts = text.Split('|');
        if (parts.Length != 6 || parts[0] != "v1" || parts[1] != "preview" || !Guid.TryParse(parts[2], out var tid) || !Guid.TryParse(parts[3], out var cid)
            || !Guid.TryParse(parts[4], out var actor) || !long.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expUnix))
        {
            return Result<PublicPreviewPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        if (tid != tenant.Tenant.TenantId)
        {
            return Result<PublicPreviewPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var exp = DateTimeOffset.FromUnixTimeSeconds(expUnix);
        if (exp <= clock.UtcNow)
        {
            return Result<PublicPreviewPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        return Result<PublicPreviewPayload>.Success(new PublicPreviewPayload(tid, cid, actor, exp));
    }

    public PublicPreviewPayload MintFor(Guid contentId, Guid actorId, DateTimeOffset now)
    {
        var ttl = TimeSpan.FromHours(Math.Clamp(options.Value.PreviewTokenTtlHours, 1, 72));
        return new PublicPreviewPayload(tenant.Tenant.TenantId, contentId, actorId, now.Add(ttl));
    }

    private string SigningKey
    {
        get
        {
            var key = options.Value.AttachmentSigningKey;
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new DomainException("public_docs.signing_key_missing", "Public documentation signing is not configured on this server.");
            }

            return key;
        }
    }

    private static string Base64Url(ReadOnlySpan<byte> data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string s)
    {
        var padded = s.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        return Convert.FromBase64String(padded);
    }
}
