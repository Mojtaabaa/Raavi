using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Configuration;
using Raavi.Identity.Application;
using Raavi.Identity.McpOAuth;
using Raavi.Infrastructure.Http;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Raavi.Identity.Api;

public static class McpOAuthConnectEndpoints
{
    public const string ConnectRateLimitPolicy = "raavi.mcp.oauth.connect";

    private static readonly string[] ResponseTypesSupported = ["code"];
    private static readonly string[] GrantTypesSupported = ["authorization_code", "refresh_token"];
    private static readonly string[] CodeChallengeMethodsSupported = ["S256"];
    private static readonly string[] DiscoveryScopesSupported =
        [.. McpOAuthScopes.SupportedProfileScopes, "openid", "offline_access"];

    public static void MapMcpOAuthConnectEndpoints(this WebApplication app)
    {
        var connect = app.MapGroup("").RequireHostKind(RaaviHostKind.Tenant);

        connect.MapMethods("/connect/authorize", [HttpMethods.Get, HttpMethods.Post], AuthorizeAsync)
            .AllowAnonymous()
            .DisableAntiforgery()
            .RequireRateLimiting(ConnectRateLimitPolicy);

        connect.MapGet("/.well-known/openid-configuration", DiscoveryDocumentAsync).AllowAnonymous();
    }

    private static async Task<IResult> DiscoveryDocumentAsync(
        HttpContext http,
        IOptions<McpOAuthOptions> oauthOptions,
        McpOAuthIssuerResolver issuerResolver,
        CancellationToken ct)
    {
        if (!oauthOptions.Value.Enabled)
        {
            return Results.NotFound();
        }

        var issuer = await issuerResolver.GetIssuerAsync(ct).ConfigureAwait(false)
                     ?? new Uri($"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}/");
        var root = issuer.AbsoluteUri.TrimEnd('/') + "/";
        return Results.Json(new
        {
            issuer = root.TrimEnd('/'),
            authorization_endpoint = root + "connect/authorize",
            token_endpoint = root + "connect/token",
            response_types_supported = ResponseTypesSupported,
            grant_types_supported = GrantTypesSupported,
            code_challenge_methods_supported = CodeChallengeMethodsSupported,
            scopes_supported = DiscoveryScopesSupported,
        });
    }

    private static async Task<IResult> AuthorizeAsync(
        HttpContext http,
        IOptions<McpOAuthOptions> oauthOptions,
        ICurrentUser current,
        McpOAuthClientService clients,
        CancellationToken ct)
    {
        if (!oauthOptions.Value.Enabled)
        {
            return Results.NotFound();
        }

        await http.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme).ConfigureAwait(false);
        var request = http.GetOpenIddictServerRequest();
        if (request is null)
        {
            return Results.Problem("The OpenID Connect request cannot be retrieved.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!current.IsAuthenticated)
        {
            var returnUrl = Uri.EscapeDataString(http.Request.Path + http.Request.QueryString);
            return Results.Redirect($"/login?returnUrl={returnUrl}");
        }

        var client = await clients.FindByClientIdAsync(request.ClientId!, ct).ConfigureAwait(false);
        if (client is null)
        {
            return Results.Forbid(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }

        var allowedScopes = new HashSet<string>(client.AllowedScopes(), StringComparer.Ordinal);
        var granted = request.GetScopes().Where(allowedScopes.Contains).ToArray();
        if (granted.Length == 0)
        {
            granted = [McpOAuthScopes.DefaultChallengeScope];
            if (!allowedScopes.Contains(McpOAuthScopes.DefaultChallengeScope))
            {
                return Results.Forbid(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
            }
        }

        var identity = new ClaimsIdentity(
            TokenValidationParameters.DefaultAuthenticationType,
            Claims.Name,
            Claims.Role);
        identity.SetClaim(Claims.Subject, current.UserId.ToString());
        identity.SetClaim("raavi:mcp_oauth_client_id", client.ClientId);
        identity.SetScopes(granted);
        identity.SetResources(McpOAuthScopes.Resource);
        identity.SetDestinations(static _ => [Destinations.AccessToken]);

        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}