namespace Raavi.Application.Abstractions.Storage;

/// <summary>
/// S3-compatible object storage (ADR-014): blobs stored by an opaque key, one bucket per deployment.
/// Falls back to local disk when no S3 is configured (development / on-premises installs).
/// </summary>
public interface IObjectStorage
{
    /// <summary>Writes the stream to storage and returns the storage key.</summary>
    Task<string> PutAsync(string key, Stream data, string contentType, CancellationToken ct);

    /// <summary>Opens a read-only stream for the given key; throws if the key does not exist.</summary>
    Task<Stream> GetAsync(string key, CancellationToken ct);

    /// <summary>Removes the object; no-op when the key does not exist.</summary>
    Task DeleteAsync(string key, CancellationToken ct);

    /// <summary>Generates a pre-signed URL valid for <paramref name="ttl"/> (S3 only; local impl returns a local path URL).</summary>
    Task<string> GetPresignedUrlAsync(string key, TimeSpan ttl, CancellationToken ct);

    /// <summary>True when the implementation stores bytes externally (S3); false for the local fallback that keeps bytes in SQL.</summary>
    bool IsExternal { get; }
}
