using System.Net;
using System.Net.Sockets;

namespace Raavi.Wiki.WebImport;

/// <summary>
/// SSRF guard for untrusted public URL fetches (web import). Denies loopback, link-local, private, multicast,
/// reserved, and cloud-metadata targets; re-checks addresses at TCP connect time.
/// </summary>
public static class PublicWebSsrfGuard
{
    public const string UrlInvalid = "web_import.url_invalid";
    public const string HostForbidden = "web_import.host_forbidden";
    public const string SchemeInvalid = "web_import.scheme_invalid";

    public static bool TryValidateUri(string? url, int maxLength, out Uri? uri, out string? code)
    {
        code = null;
        uri = null;
        if (string.IsNullOrWhiteSpace(url) || url.Length > maxLength)
        {
            code = UrlInvalid;
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed)
            || parsed.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(parsed.UserInfo)
            || !string.IsNullOrEmpty(parsed.Fragment))
        {
            code = SchemeInvalid;
            return false;
        }

        if (parsed.HostNameType == UriHostNameType.IPv4 || parsed.HostNameType == UriHostNameType.IPv6)
        {
            if (!IPAddress.TryParse(parsed.Host, out var literal) || IsForbidden(literal))
            {
                code = HostForbidden;
                return false;
            }
        }
        else
        {
            var host = parsed.Host.ToLowerInvariant();
            if (host is "localhost" or "metadata.google.internal"
                || host.EndsWith(".local", StringComparison.Ordinal)
                || host.EndsWith(".internal", StringComparison.Ordinal))
            {
                code = HostForbidden;
                return false;
            }
        }

        uri = parsed;
        return true;
    }

    public static bool IsForbidden(IPAddress ip)
    {
        ArgumentNullException.ThrowIfNull(ip);
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)
            || ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || ip.IsIPv6SiteLocal)
        {
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168))
            {
                return true;
            }

            if ((b[0] == 169 && b[1] == 254) || b[0] >= 224 || b[0] == 0 || b[0] == 127)
            {
                return true;
            }
        }

        return false;
    }

    public static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        ConnectCallback = async (context, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct).ConfigureAwait(false);
            var allowed = addresses.Where(a => !IsForbidden(a)).ToArray();
            if (allowed.Length == 0)
            {
                throw new InvalidOperationException(HostForbidden);
            }

            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, ct).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };
}