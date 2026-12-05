using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Raavi.Application.Common;

namespace Raavi.Wiki.WebImport;

public sealed record FetchedHtml(string FinalUrl, string Html, string? ContentType);

/// <summary>GET-only fetcher with redirect validation, size limits, and SSRF protection.</summary>
public sealed class PublicWebFetcher(IHttpClientFactory httpFactory, IOptions<WebImportOptions> options)
{
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "text/html",
        "application/xhtml+xml",
        "application/xml",
    };

    public async Task<Result<FetchedHtml>> FetchHtmlAsync(string url, CancellationToken ct)
    {
        var opt = options.Value;
        if (!PublicWebSsrfGuard.TryValidateUri(url, opt.MaxUrlLength, out var current, out var code))
        {
            return Result<FetchedHtml>.Failure(new Error(code!, "The URL is not valid for web import.", ErrorKind.Validation));
        }

        using var client = httpFactory.CreateClient(PublicWebFetcherHttpClient.Name);
        var redirects = 0;
        while (true)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, current);
            req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml;q=0.9,*/*;q=0.5");
            req.Headers.TryAddWithoutValidation("User-Agent", "Raavi/1.0 (+web-import)");
            using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            if (resp.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                if (redirects++ >= opt.MaxRedirects)
                {
                    return Result<FetchedHtml>.Failure(new Error("web_import.too_many_redirects", "Too many redirects.", ErrorKind.Validation));
                }

                var location = resp.Headers.Location?.AbsoluteUri ?? resp.Headers.Location?.ToString();
                if (string.IsNullOrEmpty(location))
                {
                    return Result<FetchedHtml>.Failure(new Error("web_import.redirect_invalid", "Redirect response had no location.", ErrorKind.Validation));
                }

                if (!PublicWebSsrfGuard.TryValidateUri(location, opt.MaxUrlLength, out var next, out code))
                {
                    return Result<FetchedHtml>.Failure(new Error(code!, "Redirect target is not allowed.", ErrorKind.Validation));
                }

                current = next;
                continue;
            }

            if (!resp.IsSuccessStatusCode)
            {
                return Result<FetchedHtml>.Failure(new Error("web_import.fetch_failed", "Could not retrieve the page.", ErrorKind.Validation));
            }

            var mediaType = resp.Content.Headers.ContentType?.MediaType;
            if (mediaType is not null && !AllowedContentTypes.Contains(mediaType) && !mediaType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase))
            {
                return Result<FetchedHtml>.Failure(new Error("web_import.content_type", "The response is not HTML.", ErrorKind.Validation));
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                if (ms.Length + read > opt.MaxResponseBytes)
                {
                    return Result<FetchedHtml>.Failure(new Error("web_import.too_large", "The page is too large.", ErrorKind.Validation));
                }

                ms.Write(buffer, 0, read);
            }

            var html = System.Text.Encoding.UTF8.GetString(ms.ToArray());
            return Result<FetchedHtml>.Success(new FetchedHtml(current!.ToString(), html, mediaType));
        }
    }

    public async Task<Result<(byte[] Data, string MediaType)>> FetchBytesAsync(Uri uri, long maxBytes, CancellationToken ct)
    {
        if (!PublicWebSsrfGuard.TryValidateUri(uri.ToString(), options.Value.MaxUrlLength, out var validated, out var code))
        {
            return Result<(byte[], string)>.Failure(new Error(code!, "Image URL is not allowed.", ErrorKind.Validation));
        }

        using var client = httpFactory.CreateClient(PublicWebFetcherHttpClient.Name);
        using var req = new HttpRequestMessage(HttpMethod.Get, validated);
        req.Headers.TryAddWithoutValidation("User-Agent", "Raavi/1.0 (+web-import-image)");
        using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            return Result<(byte[], string)>.Failure(new Error("web_import.image_fetch_failed", "Could not download an image.", ErrorKind.Validation));
        }

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (ms.Length + read > maxBytes)
            {
                return Result<(byte[], string)>.Failure(new Error("web_import.image_too_large", "An image is too large.", ErrorKind.Validation));
            }

            ms.Write(buffer, 0, read);
        }

        var data = ms.ToArray();
        var sniffed = Domain.Attachment.Sniff(data);
        if (sniffed.StartsWith("image/svg", StringComparison.OrdinalIgnoreCase))
        {
            return Result<(byte[], string)>.Failure(new Error("web_import.image_type", "SVG images are not imported.", ErrorKind.Validation));
        }

        if (!sniffed.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return Result<(byte[], string)>.Failure(new Error("web_import.image_type", "The file is not a supported image.", ErrorKind.Validation));
        }

        return Result<(byte[], string)>.Success((data, sniffed));
    }
}

public static class PublicWebFetcherHttpClient
{
    public const string Name = "web-import";

    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var seconds = configuration.GetValue<int?>($"{WebImportOptions.Section}:TimeoutSeconds") ?? 30;
        services.AddHttpClient(Name)
            .ConfigurePrimaryHttpMessageHandler(PublicWebSsrfGuard.CreateHandler)
            .ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(seconds));
    }
}