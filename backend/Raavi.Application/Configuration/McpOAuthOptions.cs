namespace Raavi.Application.Configuration;

/// <summary>MCP OAuth for remote HTTP clients (ADR-060 Phase 11).</summary>
public sealed class McpOAuthOptions
{
    public const string Section = "Raavi:Mcp:OAuth";

    public bool Enabled { get; set; }

    public bool AllowDynamicClientRegistration { get; set; }

    public int AccessTokenLifetimeMinutes { get; set; } = 60;

    public int RefreshTokenLifetimeDays { get; set; } = 30;
}