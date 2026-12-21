using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class McpOAuthMetadataTests(SqlServerFixture fx)
{
    private readonly IdentityTestKit _identity = new(fx);

    [Fact]
    public async Task Protected_resource_metadata_is_404_when_oauth_disabled()
    {
        var (tenant, _, _) = await _identity.TenantWithAdminAsync();
        using var client = fx.Api.ForHost(tenant.Host);
        using var response = await client.GetAsync("/.well-known/oauth-protected-resource/mcp");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task When_oauth_enabled_well_known_and_challenge_expose_rfc9728_metadata()
    {
        var (tenant, _, _) = await _identity.TenantWithAdminAsync();
        await using var factory = CreateOAuthEnabledFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri($"https://{tenant.Host}/"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

        using var meta = await client.GetAsync("/.well-known/oauth-protected-resource/mcp");
        Assert.Equal(HttpStatusCode.OK, meta.StatusCode);
        var json = JsonDocument.Parse(await meta.Content.ReadAsStringAsync());
        var resource = json.RootElement.GetProperty("resource").GetString();
        Assert.EndsWith("/mcp", resource, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(json.RootElement.GetProperty("authorization_servers").EnumerateArray(), e => e.GetString()!.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
        var scopes = json.RootElement.GetProperty("scopes_supported").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("raavi.mcp.profile.knowledge_reader", scopes);

        using var challenge = await client.GetAsync("api/v1/mcp/oauth/challenge");
        Assert.Equal(HttpStatusCode.Unauthorized, challenge.StatusCode);
        Assert.True(challenge.Headers.TryGetValues("WWW-Authenticate", out var values));
        var header = values.Single();
        Assert.Contains("resource_metadata=\"", header, StringComparison.Ordinal);
        Assert.Contains("scope=\"raavi.mcp.profile.knowledge_reader\"", header, StringComparison.Ordinal);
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
}