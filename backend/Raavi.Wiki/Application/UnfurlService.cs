using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Raavi.Wiki.Application;

public sealed record UnfurlDto(string Url, string? Title, string? Description, string? Image, string? Provider);

/// <summary>Fetches Open Graph / meta preview data for a URL. Best-effort: returns empty fields on failure.</summary>
public sealed partial class UnfurlService(IHttpClientFactory httpFactory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<UnfurlDto> UnfurlAsync(string url, CancellationToken ct)
    {
        if (!IsAllowed(url))
        {
            return new UnfurlDto(url, null, null, null, null);
        }

        try
        {
            using var client = httpFactory.CreateClient("unfurl");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("Accept", "text/html");
            req.Headers.Add("User-Agent", "Raavi/1.0 (+unfurl)");
            using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new UnfurlDto(url, null, null, null, null);
            }

            var ct2 = cts.Token;
            var html = await resp.Content.ReadAsStringAsync(ct2).ConfigureAwait(false);
            return new UnfurlDto(url,
                ExtractMeta(html, "og:title") ?? ExtractTitle(html),
                ExtractMeta(html, "og:description") ?? ExtractMeta(html, "description"),
                ExtractMeta(html, "og:image"),
                ExtractMeta(html, "og:site_name") ?? new Uri(url).Host);
        }
        catch
        {
            return new UnfurlDto(url, null, null, null, null);
        }
    }

    private static bool IsAllowed(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != "https")
        {
            return false;
        }

        if (uri.HostNameType != UriHostNameType.Dns)
        {
            return false;
        }

        // Block loopback and link-local by resolving
        if (IPAddress.TryParse(uri.Host, out var addr))
        {
            return !IPAddress.IsLoopback(addr) && !IsPrivate(addr);
        }

        var host = uri.Host.ToLowerInvariant();
        return host != "localhost" && !host.EndsWith(".local", StringComparison.Ordinal);
    }

    private static bool IsPrivate(IPAddress addr)
    {
        var b = addr.GetAddressBytes();
        if (b.Length == 4)
        {
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || b[0] == 127;
        }

        return false;
    }

    private static string? ExtractMeta(string html, string property)
    {
        var m = OgPropPattern().Match(html);
        while (m.Success)
        {
            var prop = m.Groups["prop"].Value;
            var name = m.Groups["name"].Value;
            if (string.Equals(prop, property, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, property, StringComparison.OrdinalIgnoreCase))
            {
                return WebUtility.HtmlDecode(m.Groups["content"].Value);
            }

            m = m.NextMatch();
        }

        return null;
    }

    private static string? ExtractTitle(string html)
    {
        var m = TitlePattern().Match(html);
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value.Trim()) : null;
    }

    [GeneratedRegex(@"<meta\s[^>]*(?:property=""(?<prop>[^""]+)""|name=""(?<name>[^""]+)"")[^>]*content=""(?<content>[^""]*)""|<meta\s[^>]*content=""(?<content>[^""]*)""\s[^>]*(?:property=""(?<prop>[^""]+)""|name=""(?<name>[^""]+)"")", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex OgPropPattern();

    [GeneratedRegex(@"<title[^>]*>([^<]*)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex TitlePattern();
}
