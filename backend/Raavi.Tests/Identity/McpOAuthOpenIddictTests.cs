using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Raavi.Tests.Infrastructure;

namespace Raavi.Tests.Identity;

[Collection(SqlTestGroup.Name)]
public sealed class McpOAuthOpenIddictTests(SqlServerFixture fx)
{
    private readonly IdentityTestKit _identity = new(fx);

    [Fact]
    public async Task Authorization_code_pkce_flow_returns_access_token()
    {
        var (tenant, _, email) = await _identity.TenantWithAdminAsync();
        var redirectUri = "http://localhost/callback";

        await using var factory = CreateOAuthEnabledFactory();
        var oauthAdmin = await LoginOnFactoryAsync(factory, tenant.Host, email);
        var created = await oauthAdmin.PostOkAsync("api/v1/admin/mcp/oauth-clients", new
        {
            clientIdSlug = "mcp-test",
            displayName = "MCP test",
            redirectUris = new[] { redirectUri },
            allowedScopes = new[] { "raavi.mcp.profile.knowledge_reader" },
        });
        var clientId = created.GetProperty("clientId").GetString()!;

        var (verifier, challenge) = CreatePkcePair();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri($"https://{tenant.Host}/"),
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", oauthAdmin.Cookies.Select(kv => $"{kv.Key}={kv.Value}")));

        var authorizeUrl =
            $"/connect/authorize?client_id={Uri.EscapeDataString(clientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
            "&response_type=code" +
            $"&scope={Uri.EscapeDataString("openid offline_access raavi.mcp.profile.knowledge_reader")}" +
            $"&code_challenge={challenge}" +
            "&code_challenge_method=S256" +
            $"&state={Guid.NewGuid():N}";

        using var authorize = await client.GetAsync(authorizeUrl);
        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        var location = authorize.Headers.Location!;
        Assert.StartsWith(redirectUri, location.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
        var code = QueryHelpers.ParseQuery(location.Query).TryGetValue("code", out var codeValues) ? codeValues.ToString() : null;
        Assert.False(string.IsNullOrEmpty(code));

        using var tokenResponse = await client.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = clientId,
            ["code"] = code!,
            ["redirect_uri"] = redirectUri,
            ["code_verifier"] = verifier,
        }));
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var tokenJson = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
        var accessToken = tokenJson.RootElement.GetProperty("access_token").GetString();
        Assert.False(string.IsNullOrEmpty(accessToken));

        using var meClient = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri($"https://{tenant.Host}/") });
        meClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var me = await meClient.GetAsync("api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Openid_configuration_is_available_when_oauth_enabled()
    {
        var (tenant, _, _) = await _identity.TenantWithAdminAsync();
        await using var factory = CreateOAuthEnabledFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri($"https://{tenant.Host}/") });
        using var response = await client.GetAsync("/.well-known/openid-configuration");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.TryGetProperty("authorization_endpoint", out _));
        Assert.True(json.RootElement.TryGetProperty("token_endpoint", out _));
    }

    private static async Task<Browser> LoginOnFactoryAsync(WebApplicationFactory<Program> factory, string host, string email)
    {
        var browser = new Browser(factory, host);
        await browser.PrimeAsync();
        await browser.PostOkAsync("api/v1/auth/login/local", new { email, password = IdentityTestKit.Password });
        return browser;
    }

    private WebApplicationFactory<Program> CreateOAuthEnabledFactory()
    {
        var settings = new Dictionary<string, string?>(fx.Settings) { ["Raavi:Mcp:OAuth:Enabled"] = "true" };
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Raavi:Mcp:OAuth:Enabled", "true");
            builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(settings));
            builder.ConfigureServices(fx.RegisterFakes);
        });
    }

    private static (string Verifier, string Challenge) CreatePkcePair()
    {
        var verifierBytes = RandomNumberGenerator.GetBytes(32);
        var verifier = Base64UrlEncode(verifierBytes);
        var challenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return (verifier, challenge);
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}