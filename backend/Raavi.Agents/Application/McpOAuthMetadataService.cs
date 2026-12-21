using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Application.Configuration;

namespace Raavi.Agents.Application;

public sealed class McpOAuthMetadataService(
    IOptions<McpOptions> options,
    ITenantContext tenantContext,
    ITenantUrlResolver urls)
{
    public static readonly Error OAuthDisabled = new("mcp.oauth.disabled", "MCP OAuth is not enabled for this workspace.");
    public static readonly Error TenantRequired = new("mcp.oauth.tenant_required", "Tenant host is required.");
    public static readonly Error CanonicalUrlMissing = new("mcp.oauth.canonical_url", "Workspace public URL is not configured.");

    public bool IsEnabled => options.Value.OAuth.Enabled;

    public async Task<Result<McpOAuthProtectedResourceDocument>> GetProtectedResourceDocumentAsync(CancellationToken ct)
    {
        if (!IsEnabled)
        {
            return Result<McpOAuthProtectedResourceDocument>.Failure(OAuthDisabled);
        }

        if (!tenantContext.IsResolved)
        {
            return Result<McpOAuthProtectedResourceDocument>.Failure(TenantRequired);
        }

        var baseUrl = await urls.GetCanonicalUrlAsync(tenantContext.Tenant.TenantId, ct).ConfigureAwait(false);
        if (baseUrl is null)
        {
            return Result<McpOAuthProtectedResourceDocument>.Failure(CanonicalUrlMissing);
        }

        var issuer = baseUrl.AbsoluteUri.TrimEnd('/');
        var resource = new Uri(baseUrl, "/mcp").AbsoluteUri;
        var metadataUrl = new Uri(baseUrl, "/.well-known/oauth-protected-resource/mcp").AbsoluteUri;

        var doc = new McpOAuthProtectedResourceDocument(
            resource,
            [issuer],
            ["header"],
            McpOAuthScopes.SupportedProfileScopes)
        {
            MetadataDocumentUrl = metadataUrl,
        };

        return Result<McpOAuthProtectedResourceDocument>.Success(doc);
    }

    public static string BuildWwwAuthenticateChallenge(McpOAuthProtectedResourceDocument doc) =>
        $"Bearer resource_metadata=\"{doc.MetadataDocumentUrl}\", scope=\"{McpOAuthScopes.DefaultChallengeScope}\"";
}