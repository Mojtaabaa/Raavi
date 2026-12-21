using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Storage;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record AttachmentDto(Guid Id, Guid ContentId, string FileName, string MediaType, long Size, bool IsImage, DateTimeOffset CreatedAt);

public sealed record AttachmentDownload(string FileName, string MediaType, bool Inline, byte[] Data, string Sha256);

public sealed record EditorSchemaDto(string Schema, int SchemaVersion, int MaxBytes, IReadOnlyList<EditorExtensionDto> Extensions);

public sealed record EditorExtensionDto(string Id, string Name, int Version, string Kind, bool Insertable);

/// <summary>
/// Phase-7 attachment service: upload to object storage (S3 or local fallback) or SQL for on-premises,
/// enforce per-file and per-tenant quota, serve downloads and inline previews.
/// </summary>
public sealed class AttachmentService(
    WikiDbContext db,
    PageService pages,
    IObjectStorage storage,
    ICurrentUser current,
    IClock clock,
    IConfiguration configuration)
{
    public static readonly Error TooLarge = new("attachment.too_large", "The file is too large.", ErrorKind.Validation);
    public static readonly Error Empty = new("attachment.empty", "The file is empty.", ErrorKind.Validation);
    public static readonly Error NotFound = new("attachment.not_found", "Attachment not found.", ErrorKind.NotFound);
    public static readonly Error QuotaExceeded = new("attachment.quota_exceeded", "Tenant attachment quota exceeded.", ErrorKind.Validation);

    public long MaxBytesPerFile => configuration.GetValue<long?>("Raavi:Attachments:MaxBytes") ?? 50 * 1024 * 1024;
    public long MaxBytesPerTenant => configuration.GetValue<long?>("Raavi:Attachments:MaxBytesPerTenant") ?? 10L * 1024 * 1024 * 1024; // 10 GB

    public async Task<Result<AttachmentDto>> UploadAsync(Guid contentId, string fileName, Stream content, long? declaredLength, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AttachmentDto>.Failure(loaded.Error!);
        }

        if (!loaded.Value.Rights.CanEdit)
        {
            return Result<AttachmentDto>.Failure(WikiErrors.Forbidden);
        }

        if (declaredLength > MaxBytesPerFile)
        {
            return Result<AttachmentDto>.Failure(TooLarge);
        }

        // Bounded copy: never trust the declared length.
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxBytesPerFile)
            {
                return Result<AttachmentDto>.Failure(TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }

        if (buffer.Length == 0)
        {
            return Result<AttachmentDto>.Failure(Empty);
        }

        var data = buffer.ToArray();
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(data));
        var mediaType = Attachment.ResolveMediaType(fileName, data);
        var size = data.LongLength;

        // Quota check: sum of all existing attachment sizes for this tenant.
        var tenantUsed = await db.Attachments.AsNoTracking().SumAsync(a => (long?)a.Size ?? 0L, ct).ConfigureAwait(false);
        if (tenantUsed + size > MaxBytesPerTenant)
        {
            return Result<AttachmentDto>.Failure(QuotaExceeded);
        }

        Attachment attachment;
        if (storage.IsExternal)
        {
            // S3 path: upload bytes, store only the key in SQL.
            var key = $"attachments/{contentId:N}/{Guid.NewGuid():N}/{Attachment.CleanFileName(fileName)}";
            buffer.Position = 0;
            await storage.PutAsync(key, buffer, mediaType, ct).ConfigureAwait(false);
            attachment = Attachment.CreateExternal(contentId, fileName, mediaType, size, sha256, key, current.UserId, clock.UtcNow);
        }
        else
        {
            // SQL path (on-premises / dev): store bytes inline.
            attachment = Attachment.Create(contentId, fileName, data, sha256, current.UserId, clock.UtcNow);
        }

        db.Attachments.Add(attachment);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<AttachmentDto>.Success(ToDto(attachment));
    }

    public async Task<Result<AttachmentDownload>> DownloadAsync(Guid id, CancellationToken ct)
    {
        var meta = await db.Attachments.AsNoTracking().Where(a => a.Id == id).Select(a => new { a.ContentId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (meta is null)
        {
            return Result<AttachmentDownload>.Failure(NotFound);
        }

        var loaded = await pages.LoadAsync(meta.ContentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AttachmentDownload>.Failure(NotFound);
        }

        var a = await db.Attachments.AsNoTracking().FirstAsync(x => x.Id == id, ct).ConfigureAwait(false);
        var bytes = await ResolveBytesAsync(a, ct).ConfigureAwait(false);
        return Result<AttachmentDownload>.Success(new AttachmentDownload(a.FileName, a.MediaType, a.IsImage, bytes, a.Sha256));
    }

    public async Task<Result<IReadOnlyList<AttachmentDto>>> ListAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<AttachmentDto>>.Failure(loaded.Error!);
        }

        var rows = await db.Attachments.AsNoTracking().Where(a => a.ContentId == contentId).OrderBy(a => a.CreatedAt)
            .Select(a => new AttachmentDto(a.Id, a.ContentId, a.FileName, a.MediaType, a.Size, a.MediaType.StartsWith("image/"), a.CreatedAt))
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<AttachmentDto>>.Success(rows);
    }

    /// <summary>Returns current tenant storage usage in bytes plus the configured limit.</summary>
    public async Task<(long Used, long Limit)> GetQuotaAsync(CancellationToken ct)
    {
        var used = await db.Attachments.AsNoTracking().SumAsync(a => (long?)a.Size ?? 0L, ct).ConfigureAwait(false);
        return (used, MaxBytesPerTenant);
    }

    internal async Task<byte[]> ResolveBytesAsync(Attachment a, CancellationToken ct)
    {
        if (a.StorageKey is { Length: > 0 } key)
        {
            await using var stream = await storage.GetAsync(key, ct).ConfigureAwait(false);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, ct).ConfigureAwait(false);
            return ms.ToArray();
        }

        return a.Data ?? [];
    }

    private static AttachmentDto ToDto(Attachment a) => new(a.Id, a.ContentId, a.FileName, a.MediaType, a.Size, a.IsImage, a.CreatedAt);
}

/// <summary>Editor schema discovery and server-rendered HTML.</summary>
public sealed class EditorService(WikiDbContext db, PageService pages, IPrincipalDirectory directory, DocumentHtmlRenderer renderer, LinkPathRewriteCatalog pathRewrites)
{
    public static EditorSchemaDto Schema()
    {
        var s = EditorSchema.Current;
        return new EditorSchemaDto(s.Info.Schema, s.Info.SchemaVersion, s.Info.MaxBytes,
            s.Manifests.OrderBy(m => m.Id, StringComparer.Ordinal).Select(m => new EditorExtensionDto(m.Id, m.Name, m.Version, m.Kind, m.Insertable)).ToList());
    }

    /// <summary>Sanitized HTML of the current version for a viewer (mention names resolved within the tenant).</summary>
    public async Task<Result<string>> RenderAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<string>.Failure(loaded.Error!);
        }

        if (loaded.Value.Node.CurrentVersionId is not { } versionId)
        {
            return Result<string>.Success(string.Empty);
        }

        var json = await db.PageVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => v.ContentJson).FirstAsync(ct).ConfigureAwait(false);
        var document = RaaviDocument.Parse(json);
        var mentioned = new List<Guid>();
        CollectMentions(document.Doc, mentioned);
        var names = await directory.GetUserNamesAsync(mentioned, ct).ConfigureAwait(false);
        var rules = await pathRewrites.RulesAsync(ct).ConfigureAwait(false);
        return Result<string>.Success(renderer.Render(document.Doc, names, rules));
    }

    /// <summary>Renders only the first <c>raavi.excerpt</c> node found in the page's current version as HTML. Returns null body if no excerpt node exists.</summary>
    public async Task<Result<ExcerptDto?>> RenderExcerptAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ExcerptDto?>.Failure(loaded.Error!);
        }

        if (loaded.Value.Node.CurrentVersionId is not { } versionId)
        {
            return Result<ExcerptDto?>.Success(null);
        }

        var (title, json) = await db.PageVersions.AsNoTracking()
            .Where(v => v.Id == versionId)
            .Select(v => new { v.Title, v.ContentJson })
            .Select(x => ValueTuple.Create(x.Title, x.ContentJson))
            .FirstAsync(ct).ConfigureAwait(false);

        var document = RaaviDocument.Parse(json);
        var excerptNode = FindExcerpt(document.Doc);
        if (excerptNode is null)
        {
            return Result<ExcerptDto?>.Success(null);
        }

        var mentioned = new List<Guid>();
        CollectMentions(excerptNode, mentioned);
        var names = await directory.GetUserNamesAsync(mentioned, ct).ConfigureAwait(false);
        var sb = new System.Text.StringBuilder();
        var rules = await pathRewrites.RulesAsync(ct).ConfigureAwait(false);
        var html = renderer.RenderChildren(excerptNode, sb, new DocumentHtmlRenderer.RenderContext(names, rules));
        return Result<ExcerptDto?>.Success(new ExcerptDto(contentId, title, html));
    }

    /// <summary>Title-only search across all published pages the caller may view (macro picker).</summary>
    public async Task<Result<IReadOnlyList<ContentListItemDto>>> SearchTitlesAsync(string q, int limit, CancellationToken ct)
    {
        q = q.Trim();
        if (string.IsNullOrEmpty(q))
        {
            return Result<IReadOnlyList<ContentListItemDto>>.Success([]);
        }

        var candidates = await (
            from n in db.Nodes.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on n.SpaceId equals s.Id
            where n.ContentType == "page"
                  && n.CurrentVersionId != null
                  && n.DeletedAt == null
                  && s.Status == SpaceStatus.Active
                  && EF.Functions.Like(n.Title, $"%{q}%")
            orderby n.UpdatedAt descending
            select new { n.Id, n.Title, n.Slug, n.SpaceId, SpaceKey = s.Key, n.UpdatedAt }
        ).Take(Math.Clamp(limit, 1, 30)).ToListAsync(ct).ConfigureAwait(false);

        var results = candidates
            .Select(x => new ContentListItemDto(x.Id, "page", x.Title, x.Slug, x.SpaceId, x.SpaceKey, string.Empty, x.UpdatedAt))
            .ToList();
        return Result<IReadOnlyList<ContentListItemDto>>.Success(results);
    }

    private static JsonObject? FindExcerpt(JsonObject node)
    {
        if (node["type"]?.GetValue<string>() == "excerpt")
        {
            return node;
        }

        if (node["content"] is JsonArray children)
        {
            foreach (var c in children.OfType<JsonObject>())
            {
                var found = FindExcerpt(c);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static void CollectMentions(JsonObject node, List<Guid> ids)
    {
        if (node["type"]?.GetValue<string>() == "mention" && Guid.TryParse(node["attrs"]?["id"]?.GetValue<string>(), out var id))
        {
            ids.Add(id);
        }

        if (node["content"] is JsonArray children)
        {
            foreach (var c in children.OfType<JsonObject>())
            {
                CollectMentions(c, ids);
            }
        }
    }
}

public sealed record ExcerptDto(Guid PageId, string Title, string Html);
