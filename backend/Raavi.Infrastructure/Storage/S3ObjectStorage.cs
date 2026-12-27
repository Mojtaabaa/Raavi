using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;
using Raavi.Application.Abstractions.Storage;

namespace Raavi.Infrastructure.Storage;

/// <summary>
/// AWS S3 (or any S3-compatible endpoint such as MinIO) object storage.
/// Configuration keys:
///   Raavi:Attachments:S3:BucketName    (required)
///   Raavi:Attachments:S3:Region        (optional, default us-east-1)
///   Raavi:Attachments:S3:ServiceUrl    (optional, for MinIO / custom endpoint)
///   Raavi:Attachments:S3:AccessKey     (optional, falls back to IAM role / instance profile)
///   Raavi:Attachments:S3:SecretKey     (optional)
/// </summary>
public sealed class S3ObjectStorage : IObjectStorage, IAsyncDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;

    public bool IsExternal => true;

    public S3ObjectStorage(IConfiguration configuration)
    {
        var section = configuration.GetSection("Raavi:Attachments:S3");
        _bucket = section["BucketName"] ?? throw new InvalidOperationException("Raavi:Attachments:S3:BucketName is required.");
        var region = RegionEndpoint.GetBySystemName(section["Region"] ?? "us-east-1");
        var config = new AmazonS3Config { RegionEndpoint = region };
        if (section["ServiceUrl"] is { Length: > 0 } url)
        {
            config.ServiceURL = url;
            config.ForcePathStyle = true;
        }

        var accessKey = section["AccessKey"];
        var secretKey = section["SecretKey"];
        _client = accessKey is { Length: > 0 } && secretKey is { Length: > 0 }
            ? new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config)
            : new AmazonS3Client(config);
    }

    public async Task<string> PutAsync(string key, Stream data, string contentType, CancellationToken ct)
    {
        var req = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = data,
            ContentType = contentType,
            ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256,
        };
        await _client.PutObjectAsync(req, ct).ConfigureAwait(false);
        return key;
    }

    public async Task<Stream> GetAsync(string key, CancellationToken ct)
    {
        var req = new GetObjectRequest { BucketName = _bucket, Key = key };
        var resp = await _client.GetObjectAsync(req, ct).ConfigureAwait(false);
        return resp.ResponseStream;
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
    {
        try
        {
            await _client.DeleteObjectAsync(_bucket, key, ct).ConfigureAwait(false);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // already gone — treat as success
        }
    }

    public async Task<string> GetPresignedUrlAsync(string key, TimeSpan ttl, CancellationToken ct)
    {
        var req = new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = key,
            Expires = DateTime.UtcNow.Add(ttl),
            Verb = HttpVerb.GET,
            Protocol = Protocol.HTTPS,
        };
        return await Task.FromResult(_client.GetPreSignedURL(req)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
