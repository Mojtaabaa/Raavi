namespace Raavi.Application.Configuration;

/// <summary>Logical OAuth scopes for MCP profiles.</summary>
public static class McpOAuthScopes
{
    public const string Resource = "raavi-mcp";

    public const string DefaultChallengeScope = "raavi.mcp.profile.knowledge_reader";

    public static readonly string[] SupportedProfileScopes =
    [
        "raavi.mcp.profile.knowledge_reader",
        "raavi.mcp.profile.knowledge_editor",
        "raavi.mcp.profile.developer_agent",
        "raavi.mcp.profile.project_manager",
        "raavi.mcp.profile.governance_agent",
        "raavi.mcp.profile.admin_agent",
    ];
}