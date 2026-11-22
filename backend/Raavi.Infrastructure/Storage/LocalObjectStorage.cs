using Microsoft.Extensions.Configuration;
using Raavi.Application.Abstractions.Storage;

namespace Raavi.Infrastructure.Storage;

/// <summary>
/// Local-disk object storage for development and on-premises deployments that don't have S3.
/// Files are written to <c>Raavi:Attachments:LocalStoragePath</c> (default: ./raavi-attachments).
/// </summary>
public sealed class LocalObjectStorage(IConfiguration configuration) : IObjectStorage
{
    public bool IsExternal => false;

    private string Root => Path.GetFullPath(
        configuration["Raavi:Attachments:LocalStoragePath"] ?? Path.Combine(AppContext.BaseDirectory, "raavi-attachments"));

    public async Task<string> PutAsync(string key, Stream data, string contentType, CancellationToken ct)
    {
        var path = FilePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await data.CopyToAsync(file, ct).ConfigureAwait(false);
        return key;
    }

    public Task<Stream> GetAsync(string key, CancellationToken ct)
    {
        var path = FilePath(key);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Object not found: {key}", path);
        }

        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var path = FilePath(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task<string> GetPresignedUrlAsync(string key, TimeSpan ttl, CancellationToken ct) =>
        Task.FromResult($"/api/v1/attachments-storage/{Uri.EscapeDataString(key)}");

    private string FilePath(string key) => Path.Combine(Root, key.Replace('/', Path.DirectorySeparatorChar));
}
