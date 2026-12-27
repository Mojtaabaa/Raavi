using System.Text;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>
/// Attachments-lite (Phase 4): a file owned by one content item, stored in SQL Server. Phase 7 moves the bytes to object
/// storage (ADR-014) and adds versions, quotas, scanning and previews; the id and the download endpoint stay stable.
/// </summary>
public sealed class Attachment : Entity, ITenantOwned
{
    public const int MaxFileNameLength = 255;

    private Attachment() { }

    public Guid TenantId { get; private set; }

    public Guid ContentId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    /// <summary>Media type from magic bytes, safe extension hints, and UTF-8 text heuristics — never the client's Content-Type.</summary>
    public string MediaType { get; private set; } = "application/octet-stream";

    public long Size { get; private set; }

    public string Sha256 { get; private set; } = string.Empty;

    /// <summary>Bytes stored in SQL (Phase 4). Null when <see cref="StorageKey"/> is set (Phase 7 / S3).</summary>
    public byte[]? Data { get; private set; }

    /// <summary>Object-storage key (S3 path). Null for SQL-backed attachments.</summary>
    public string? StorageKey { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsImage => MediaType.StartsWith("image/", StringComparison.Ordinal);

    public static Attachment Create(Guid contentId, string fileName, byte[] data, string sha256, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new Attachment
        {
            ContentId = contentId,
            FileName = CleanFileName(fileName),
            MediaType = ResolveMediaType(CleanFileName(fileName), data),
            Size = data.LongLength,
            Sha256 = sha256,
            Data = data,
            CreatedBy = userId,
            CreatedAt = now,
        };
    }

    /// <summary>Creates an attachment whose bytes live in object storage (S3 / Phase 7). Data stays null.</summary>
    public static Attachment CreateExternal(Guid contentId, string fileName, string mediaType, long size, string sha256, string storageKey, Guid userId, DateTimeOffset now) =>
        new()
        {
            ContentId = contentId,
            FileName = CleanFileName(fileName),
            MediaType = mediaType,
            Size = size,
            Sha256 = sha256,
            StorageKey = storageKey,
            CreatedBy = userId,
            CreatedAt = now,
        };

    /// <summary>Strips paths and control characters; keeps Unicode (Persian) names.</summary>
    /// <summary>An imported file: keeps its original time and the deterministic id the converted page bodies already reference.</summary>
    public static Attachment Import(Guid id, Guid contentId, string fileName, byte[] data, string sha256, Guid userId, DateTimeOffset createdAt)
    {
        var a = Create(contentId, fileName, data, sha256, userId, createdAt);
        return new Attachment
        {
            Id = id,
            ContentId = a.ContentId,
            FileName = a.FileName,
            MediaType = a.MediaType,
            Size = a.Size,
            Sha256 = a.Sha256,
            Data = a.Data,
            CreatedBy = a.CreatedBy,
            CreatedAt = a.CreatedAt,
        };
    }

    /// <summary>The source delivers different bytes for an imported file (re-conversion refreshes it); the id and page stay.</summary>
    public void ReplaceImportedContent(byte[] data, string sha256)
    {
        ArgumentNullException.ThrowIfNull(data);
        Data = data;
        StorageKey = null;
        Size = data.LongLength;
        Sha256 = sha256;
        MediaType = ResolveMediaType(FileName, data);
    }

    /// <summary>True when bytes live in object storage (not SQL).</summary>
    public bool IsExternal => StorageKey is not null;

    public static string CleanFileName(string? name)
    {
        var n = Path.GetFileName((name ?? string.Empty).Replace('\\', '/'));
        n = new string(n.Where(c => !char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?')).ToArray()).Trim().Trim('.');
        if (n.Length == 0)
        {
            n = "file";
        }

        return n.Length > MaxFileNameLength ? n[..MaxFileNameLength] : n;
    }

    /// <summary>Magic-byte detection for the formats that are displayed inline. SVG is deliberately not an image (scripts).</summary>
    public static string Sniff(ReadOnlySpan<byte> d)
    {
        if (d.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (d.StartsWith("GIF87a"u8) || d.StartsWith("GIF89a"u8))
        {
            return "image/gif";
        }

        if (d.Length >= 12 && d[..4].SequenceEqual("RIFF"u8) && d[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        if (d.StartsWith("%PDF-"u8))
        {
            return "application/pdf";
        }

        if (d.StartsWith("ID3"u8) || (d.Length >= 2 && d[0] == 0xFF && (d[1] & 0xE0) == 0xE0))
        {
            return "audio/mpeg";
        }

        if (d.StartsWith("OggS"u8))
        {
            return "audio/ogg";
        }

        if (d.Length >= 12 && d[4..8].SequenceEqual("ftyp"u8))
        {
            return "video/mp4";
        }

        if (d.Length >= 12 && d[..4].SequenceEqual("RIFF"u8) && d[8..12].SequenceEqual("WAVE"u8))
        {
            return "audio/wav";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0x1A, 0x45, 0xDF, 0xA3]))
        {
            return "video/webm";
        }

        return "application/octet-stream";
    }

    /// <summary>Sniff first, then extension / UTF-8 text when bytes are inconclusive.</summary>
    public static string ResolveMediaType(string fileName, ReadOnlySpan<byte> data)
    {
        var sniffed = Sniff(data);
        if (LooksLikeUtf8Text(data)
            && (sniffed.StartsWith("video/", StringComparison.Ordinal)
                || sniffed.StartsWith("audio/", StringComparison.Ordinal)
                || string.Equals(sniffed, "application/octet-stream", StringComparison.Ordinal)))
        {
            return "text/plain";
        }

        if (!string.Equals(sniffed, "application/octet-stream", StringComparison.Ordinal))
        {
            return sniffed;
        }

        if (TryMediaTypeFromExtension(fileName, out var fromExt))
        {
            return fromExt;
        }

        if (LooksLikeUtf8Text(data))
        {
            return "text/plain";
        }

        return sniffed;
    }

    public static bool TryMediaTypeFromExtension(string fileName, out string mediaType)
    {
        mediaType = string.Empty;
        var ext = Path.GetExtension(fileName);
        if (ext.Length == 0)
        {
            return false;
        }

        var mapped = ext.ToLowerInvariant() switch
        {
            ".txt" or ".log" or ".ini" or ".cfg" => "text/plain",
            ".md" or ".markdown" => "text/markdown",
            ".csv" => "text/csv",
            ".json" => "application/json",
            ".xml" or ".xsl" => "application/xml",
            ".sql" or ".cs" or ".py" or ".js" or ".ts" or ".css" or ".html" or ".htm" or ".yaml" or ".yml" => "text/plain",
            ".svg" => "image/svg+xml",
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            ".ogg" or ".oga" => "audio/ogg",
            ".m4a" => "audio/mp4",
            ".webm" => "video/webm",
            ".mp4" or ".m4v" => "video/mp4",
            ".mov" => "video/quicktime",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            _ => null,
        };

        if (mapped is null)
        {
            return false;
        }

        mediaType = mapped;
        return true;
    }

    public const int MaxTextSniffBytes = 512 * 1024;

    public static bool LooksLikeUtf8Text(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0 || data.Length > MaxTextSniffBytes)
        {
            return false;
        }

        if (data.Contains((byte)0))
        {
            return false;
        }

        if (!IsValidUtf8(data))
        {
            return false;
        }

        foreach (var c in Encoding.UTF8.GetString(data))
        {
            if (char.IsControl(c) && c is not '\t' and not '\n' and not '\r')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidUtf8(ReadOnlySpan<byte> data)
    {
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        try
        {
            _ = encoding.GetString(data);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    public static bool IsSafeRasterImage(string mediaType) =>
        mediaType.StartsWith("image/", StringComparison.Ordinal)
        && !string.Equals(mediaType, "image/svg+xml", StringComparison.Ordinal);

    public static bool IsTextPreviewType(string mediaType) =>
        mediaType.StartsWith("text/", StringComparison.Ordinal)
        || string.Equals(mediaType, "application/json", StringComparison.Ordinal)
        || string.Equals(mediaType, "application/xml", StringComparison.Ordinal);

    public static bool SupportsInlineBrowserDisplay(string mediaType) =>
        IsSafeRasterImage(mediaType)
        || string.Equals(mediaType, "application/pdf", StringComparison.Ordinal)
        || string.Equals(mediaType, "image/svg+xml", StringComparison.Ordinal)
        || mediaType.StartsWith("audio/", StringComparison.Ordinal)
        || mediaType.StartsWith("video/", StringComparison.Ordinal)
        || IsTextPreviewType(mediaType);

    /// <summary>Content-Type for <c>/preview</c> responses; octet-stream when the browser cannot render safely.</summary>
    public static string GetPreviewServeType(string mediaType) =>
        SupportsInlineBrowserDisplay(mediaType) ? mediaType : "application/octet-stream";
}
