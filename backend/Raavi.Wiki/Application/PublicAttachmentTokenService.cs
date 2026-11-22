using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Configuration;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using System.Text.Json.Nodes;

namespace Raavi.Wiki.Application;

public sealed record PublicAttachmentTokenPayload(Guid TenantId, Guid AttachmentId, Guid ContentId, Guid PageVersionId, DateTimeOffset ExpiresAt);

/// <summary>HMAC attachment tokens for anonymous readers (ADR-058).</summary>
public sealed class PublicAttachmentTokenService(
    ITenantContext tenant,
    IClock clock,
    IOptions<PublicDocumentationOptions> options,
    IPublicReadAuthorizer authorizer,
    WikiDbContext db,
    AttachmentService attachmentService)
{
    public string Mint(PublicAttachmentTokenPayload payload)
    {
        var exp = payload.ExpiresAt.ToUnixTimeSeconds();
        var body = FormPayload(payload.TenantId, payload.AttachmentId, payload.ContentId, payload.PageVersionId, exp);
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        return $"{Base64Url(bodyBytes)}.{Base64Url(Sign(bodyBytes))}";
    }

    public Result<PublicAttachmentTokenPayload> ValidateFormat(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        var dot = token.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot >= token.Length - 1)
        {
            return Result<PublicAttachmentTokenPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var payload = token[..dot];
        var sig = token[(dot + 1)..];
        byte[] payloadBytes;
        byte[] sigBytes;
        try
        {
            payloadBytes = Base64UrlDecode(payload);
            sigBytes = Base64UrlDecode(sig);
        }
        catch (FormatException)
        {
            return Result<PublicAttachmentTokenPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var expected = Sign(payloadBytes);
        if (!CryptographicOperations.FixedTimeEquals(expected, sigBytes))
        {
            return Result<PublicAttachmentTokenPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var text = Encoding.UTF8.GetString(payloadBytes);
        var parts = text.Split('|');
        if (parts.Length != 6 || parts[0] != "v1" || !Guid.TryParse(parts[1], out var tid) || !Guid.TryParse(parts[2], out var aid)
            || !Guid.TryParse(parts[3], out var cid) || !Guid.TryParse(parts[4], out var vid) || !long.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expUnix))
        {
            return Result<PublicAttachmentTokenPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        if (tid != tenant.Tenant.TenantId)
        {
            return Result<PublicAttachmentTokenPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        var exp = DateTimeOffset.FromUnixTimeSeconds(expUnix);
        if (exp <= clock.UtcNow)
        {
            return Result<PublicAttachmentTokenPayload>.Failure(PublicDocumentationErrors.NotFound);
        }

        return Result<PublicAttachmentTokenPayload>.Success(new PublicAttachmentTokenPayload(tid, aid, cid, vid, exp));
    }

    public async Task<Result<AttachmentDownload>> DownloadAsync(string token, CancellationToken ct)
    {
        var parsed = ValidateFormat(token);
        if (!parsed.IsSuccess)
        {
            return Result<AttachmentDownload>.Failure(parsed.Error!);
        }

        var p = parsed.Value;
        if (!await authorizer.CanReadPageAsync(p.ContentId, ct).ConfigureAwait(false))
        {
            return Result<AttachmentDownload>.Failure(AttachmentService.NotFound);
        }

        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == p.ContentId, ct).ConfigureAwait(false);
        if (node?.CurrentVersionId != p.PageVersionId)
        {
            return Result<AttachmentDownload>.Failure(AttachmentService.NotFound);
        }

        var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == p.PageVersionId).Select(v => v.ContentJson).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (json is null || !PublicDocumentAttachments.ContainsAttachment(RaaviDocument.Parse(json).Doc, p.AttachmentId))
        {
            return Result<AttachmentDownload>.Failure(AttachmentService.NotFound);
        }

        var row = await db.Attachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == p.AttachmentId && a.ContentId == p.ContentId, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<AttachmentDownload>.Failure(AttachmentService.NotFound);
        }

        var bytes = await attachmentService.ResolveBytesAsync(row, ct).ConfigureAwait(false);
        return Result<AttachmentDownload>.Success(new AttachmentDownload(row.FileName, row.MediaType, row.IsImage, bytes, row.Sha256));
    }

    public IReadOnlyDictionary<Guid, string> MintForDocument(Guid contentId, Guid pageVersionId, RaaviDocument document, DateTimeOffset now)
    {
        var ttl = TimeSpan.FromHours(Math.Clamp(options.Value.AttachmentTokenTtlHours, 1, 168));
        var exp = now.Add(ttl);
        var ids = PublicDocumentAttachments.Collect(document.Doc);
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var tid = tenant.Tenant.TenantId;
        _ = RequireSigningKey();

        var map = new Dictionary<Guid, string>(ids.Count);
        foreach (var id in ids)
        {
            map[id] = Mint(new PublicAttachmentTokenPayload(tid, id, contentId, pageVersionId, exp));
        }

        return map;
    }

    private byte[] Sign(byte[] payload) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(RequireSigningKey()), payload);

    private string RequireSigningKey()
    {
        var key = options.Value.AttachmentSigningKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new DomainException("public_docs.signing_key_missing", "Public documentation signing is not configured on this server.");
        }

        return key;
    }

    private static string FormPayload(Guid tenantId, Guid attachmentId, Guid contentId, Guid pageVersionId, long expUnix) =>
        string.Create(CultureInfo.InvariantCulture, $"v1|{tenantId:N}|{attachmentId:N}|{contentId:N}|{pageVersionId:N}|{expUnix}");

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

/// <summary>Walks Raavi Document JSON for attachment references.</summary>
public static class PublicDocumentAttachments
{
    public static HashSet<Guid> Collect(JsonObject doc)
    {
        var ids = new HashSet<Guid>();
        Walk(doc, ids);
        return ids;
    }

    public static bool ContainsAttachment(JsonObject doc, Guid attachmentId) => Collect(doc).Contains(attachmentId);

    private static void Walk(JsonObject node, HashSet<Guid> ids)
    {
        if (node["attrs"] is JsonObject attrs
            && attrs.TryGetPropertyValue("attachmentId", out var raw)
            && Guid.TryParse(raw?.GetValue<string>(), out var id))
        {
            ids.Add(id);
        }

        if (node["content"] is JsonArray children)
        {
            foreach (var c in children.OfType<JsonObject>())
            {
                Walk(c, ids);
            }
        }
    }
}
