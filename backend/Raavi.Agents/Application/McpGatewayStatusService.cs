using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Raavi.Agents.Application;

public sealed record McpGatewayStatusDto(
    bool Configured,
    bool Reachable,
    int? HttpStatus,
    string? Product,
    string? Version,
    string? Detail);

public sealed class McpGatewayStatusService(IHttpClientFactory httpClientFactory, IOptions<McpOptions> options)
{
    public async Task<McpGatewayStatusDto> ProbeAsync(CancellationToken ct)
    {
        var url = options.Value.GatewayHealthUrl?.Trim();
        if (string.IsNullOrEmpty(url))
        {
            return new McpGatewayStatusDto(false, false, null, null, null, "not_configured");
        }

        try
        {
            var client = httpClientFactory.CreateClient(McpGatewayStatusServiceExtensions.HttpClientName);
            using var response = await client.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new McpGatewayStatusDto(true, false, (int)response.StatusCode, null, null, response.ReasonPhrase);
            }

            var body = await response.Content.ReadFromJsonAsync<HealthBody>(ct).ConfigureAwait(false);
            return new McpGatewayStatusDto(
                true,
                true,
                (int)response.StatusCode,
                body?.Product,
                body?.Version,
                body?.Status);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return new McpGatewayStatusDto(true, false, null, null, null, ex.Message);
        }
    }

    private sealed record HealthBody(string? Status, string? Product, string? Version);
}

internal static class McpGatewayStatusServiceExtensions
{
    public const string HttpClientName = "raavi-mcp-gateway";

    public static IHttpClientBuilder AddMcpGatewayHealthClient(this IServiceCollection services)
    {
        return services.AddHttpClient(HttpClientName, c =>
        {
            c.Timeout = TimeSpan.FromSeconds(5);
        });
    }
}