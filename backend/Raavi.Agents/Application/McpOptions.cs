using Raavi.Application.Configuration;

namespace Raavi.Agents.Application;

public sealed class McpOptions
{
    public const string Section = "Raavi:Mcp";

    /// <summary>Optional loopback URL for GET /health (e.g. http://127.0.0.1:7823/health behind IIS /mcp).</summary>
    public string? GatewayHealthUrl { get; set; }

    public McpOAuthOptions OAuth { get; set; } = new();
}