using System.Text.Json.Serialization;

namespace Raavi.Agents.Application;

/// <summary>RFC 9728 protected resource metadata for the tenant MCP HTTP resource (<c>/mcp</c>).</summary>
public sealed record McpOAuthProtectedResourceDocument(
    [property: JsonPropertyName("resource")] string Resource,
    [property: JsonPropertyName("authorization_servers")] IReadOnlyList<string> AuthorizationServers,
    [property: JsonPropertyName("bearer_methods_supported")] IReadOnlyList<string> BearerMethodsSupported,
    [property: JsonPropertyName("scopes_supported")] IReadOnlyList<string> ScopesSupported)
{
    [JsonIgnore]
    public string MetadataDocumentUrl { get; init; } = "";
}