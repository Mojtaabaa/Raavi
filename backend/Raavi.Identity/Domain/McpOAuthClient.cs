using System.Text.Json;
using Raavi.Domain.Common;

namespace Raavi.Identity.Domain;

/// <summary>Tenant-owned MCP OAuth client registry (ADR-060 Phase 11). OpenIddict application rows mirror this record.</summary>
public sealed class McpOAuthClient : Entity, ITenantOwned
{
    public const int MaxClientIdLength = 200;
    public const int MaxDisplayNameLength = 200;
    public const int MaxRedirectUrisJsonLength = 4000;
    public const int MaxScopesJsonLength = 2000;

    private McpOAuthClient() { }

    public Guid TenantId { get; private set; }

    /// <summary>OAuth client_id (globally unique across tenants).</summary>
    public string ClientId { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>OpenIddict application primary key.</summary>
    public string? OpenIddictApplicationId { get; private set; }

    public string RedirectUrisJson { get; private set; } = "[]";

    public string AllowedScopesJson { get; private set; } = "[]";

    public bool Disabled { get; private set; }

    public bool CreatedFromDynamicRegistration { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<string> RedirectUris() =>
        JsonSerializer.Deserialize<string[]>(RedirectUrisJson) ?? [];

    public IReadOnlyList<string> AllowedScopes() =>
        JsonSerializer.Deserialize<string[]>(AllowedScopesJson) ?? [];

    public void SetOpenIddictApplicationId(string id) => OpenIddictApplicationId = id;

    public void Disable(DateTimeOffset now)
    {
        Disabled = true;
        UpdatedAt = now;
    }

    public void Update(string displayName, IReadOnlyList<string> redirectUris, IReadOnlyList<string> scopes, DateTimeOffset now)
    {
        DisplayName = displayName;
        RedirectUrisJson = JsonSerializer.Serialize(redirectUris);
        AllowedScopesJson = JsonSerializer.Serialize(scopes);
        UpdatedAt = now;
    }

    public static McpOAuthClient Create(
        Guid tenantId,
        string clientId,
        string displayName,
        IReadOnlyList<string> redirectUris,
        IReadOnlyList<string> scopes,
        DateTimeOffset now,
        bool fromDynamicRegistration = false)
    {
        ValidateClientId(clientId);
        ValidateDisplayName(displayName);
        ValidateRedirectUris(redirectUris);

        return new McpOAuthClient
        {
            TenantId = tenantId,
            ClientId = clientId.Trim(),
            DisplayName = displayName.Trim(),
            RedirectUrisJson = JsonSerializer.Serialize(redirectUris),
            AllowedScopesJson = JsonSerializer.Serialize(scopes),
            CreatedAt = now,
            UpdatedAt = now,
            CreatedFromDynamicRegistration = fromDynamicRegistration,
        };
    }

    public static void ValidateClientId(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > MaxClientIdLength)
        {
            throw new DomainException("mcp.oauth.client_id_invalid", $"Client id is required (max {MaxClientIdLength} chars).");
        }
    }

    public static void ValidateDisplayName(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > MaxDisplayNameLength)
        {
            throw new DomainException("mcp.oauth.display_name_invalid", $"Display name is required (max {MaxDisplayNameLength} chars).");
        }
    }

    public static void ValidateRedirectUris(IReadOnlyList<string> uris)
    {
        if (uris.Count == 0 || uris.Count > 20)
        {
            throw new DomainException("mcp.oauth.redirect_uris_invalid", "At least one redirect URI is required (max 20).");
        }

        foreach (var uri in uris)
        {
            if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
            {
                throw new DomainException("mcp.oauth.redirect_uris_invalid", "Redirect URIs must be absolute.");
            }

            if (parsed.Scheme is not ("https" or "http"))
            {
                throw new DomainException("mcp.oauth.redirect_uris_invalid", "Redirect URIs must use http or https.");
            }

            if (parsed.Scheme == "http" && parsed.Host is not ("localhost" or "127.0.0.1" or "[::1]"))
            {
                throw new DomainException("mcp.oauth.redirect_uris_invalid", "http redirect URIs are only allowed for loopback hosts.");
            }
        }
    }

}