using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Agents.Application;
using Raavi.Infrastructure.Http;

namespace Raavi.Agents.Api;

public static class McpOAuthEndpoints
{
    public static void MapMcpOAuthWellKnownEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/.well-known/oauth-protected-resource/mcp", ProtectedResourceHandler)
            .RequireHostKind(RaaviHostKind.Tenant)
            .AllowAnonymous()
            .DisableHttpMetrics();

        app.MapGet("/.well-known/oauth-protected-resource", ProtectedResourceHandler)
            .RequireHostKind(RaaviHostKind.Tenant)
            .AllowAnonymous()
            .DisableHttpMetrics();
    }

    public static void MapMcpOAuthApiEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("mcp/oauth").RequireHostKind(RaaviHostKind.Tenant);

        g.MapGet("/protected-resource", ProtectedResourceHandler).AllowAnonymous();
        g.MapGet("/challenge", ChallengeHandler).AllowAnonymous();
    }

    private static async Task<IResult> ProtectedResourceHandler(McpOAuthMetadataService svc, CancellationToken ct)
    {
        var doc = await svc.GetProtectedResourceDocumentAsync(ct).ConfigureAwait(false);
        if (!doc.IsSuccess)
        {
            return doc.Error!.Code == McpOAuthMetadataService.OAuthDisabled.Code
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found")
                : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: doc.Error.Message, extensions: new Dictionary<string, object?> { ["code"] = doc.Error.Code });
        }

        return Results.Json(doc.Value);
    }

    private static async Task<IResult> ChallengeHandler(HttpContext http, McpOAuthMetadataService svc, CancellationToken ct)
    {
        var doc = await svc.GetProtectedResourceDocumentAsync(ct).ConfigureAwait(false);
        if (!doc.IsSuccess)
        {
            return doc.Error!.Code == McpOAuthMetadataService.OAuthDisabled.Code
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found")
                : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: doc.Error.Message);
        }

        http.Response.Headers.WWWAuthenticate = McpOAuthMetadataService.BuildWwwAuthenticateChallenge(doc.Value!);
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Authentication required",
            detail: "Provide a Bearer access token or complete OAuth authorization for this MCP resource.",
            extensions: new Dictionary<string, object?> { ["code"] = "mcp.oauth.authentication_required" });
    }
}