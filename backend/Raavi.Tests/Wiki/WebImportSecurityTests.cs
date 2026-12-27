using System.Net;
using Raavi.Wiki.WebImport;

namespace Raavi.Tests.Wiki;

public sealed class WebImportSecurityTests
{
    [Theory]
    [InlineData("https://example.com/article")]
    [InlineData("http://example.org/path")]
    public void Public_urls_are_accepted(string url)
    {
        Assert.True(PublicWebSsrfGuard.TryValidateUri(url, 2048, out _, out _));
    }

    [Theory]
    [InlineData("ftp://example.com/x")]
    [InlineData("https://user:pass@example.com/x")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://localhost/")]
    [InlineData("http://169.254.169.254/")]
    public void Dangerous_urls_are_rejected(string url)
    {
        Assert.False(PublicWebSsrfGuard.TryValidateUri(url, 2048, out _, out var code));
        Assert.NotNull(code);
    }

    [Fact]
    public void Private_ipv4_is_forbidden()
    {
        Assert.True(IPAddress.TryParse("10.0.0.1", out var ip));
        Assert.True(PublicWebSsrfGuard.IsForbidden(ip));
    }
}