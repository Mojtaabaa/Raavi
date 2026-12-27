using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Tests.Infrastructure;
using Xunit.Abstractions;

namespace Raavi.Tests.Api;

/// <summary>
/// ASVS V4 guard (Phase 12e): every HTTP endpoint the API exposes must require authorization, except an explicit, reviewed list of anonymous ones.
/// A new endpoint that forgets <c>RequireAuthorization</c> fails here instead of shipping open.
/// </summary>
[Collection(SqlTestGroup.Name)]
public sealed class EndpointAuthorizationTests(SqlServerFixture fx, ITestOutputHelper output)
{
    // Anonymous on purpose. Add to this list only after reviewing why the endpoint cannot require a session.
    private static readonly string[] AnonymousAllowList =
    [
        "* /health/live", "* /health/ready", "GET /health/status",
        // SPA bootstrap and login-page discovery (rate limited, expose only public tenant information)
        "GET /api/v1/host/context", "GET /api/v1/host/logo", "GET /api/v1/discovery/tenants/{code}",
        // JSON 404 for unknown API paths
        "* /api/{**path}",
        // OpenAPI document: mapped only when the environment is Development (Program.cs)
        "GET /openapi/{documentName}.json",
        // sign-in, sign-up, password reset and external login start/callback
        "GET /api/v1/auth/antiforgery",
        "GET /api/v1/auth/callback/{providerId}",
        "GET /api/v1/auth/providers",
        "POST /api/v1/errors/client",
        "GET /api/v1/auth/system/options",
        "GET /api/v1/auth/relay/{providerId}",
        "GET /api/v1/auth/relay/complete",
        "POST /api/v1/auth/invitations/accept",
        "POST /api/v1/auth/invitations/inspect",
        "POST /api/v1/auth/login/{providerId}/begin",
        "POST /api/v1/auth/login/credentials/{providerId}",
        "POST /api/v1/auth/login/local",
        "POST /api/v1/auth/logout",
        "POST /api/v1/auth/system/first-login",
        "POST /api/v1/auth/system/login",
        "POST /api/v1/auth/system/setup/begin",
        "POST /api/v1/auth/system/setup/complete",
        "POST /api/v1/auth/system/setup/inspect",
        // collaboration server -> API calls, authenticated by the HMAC signature middleware (it covers the whole /internal/collaboration prefix; jwks is the public key)
        "GET /internal/collaboration/documents/{name}/state",
        "GET /internal/collaboration/jwks",
        "POST /internal/collaboration/check",
        "POST /internal/collaboration/documents/{name}/snapshot",
        "POST /internal/collaboration/documents/{name}/updates",
        // Public documentation portal (ADR-058): read-only GET/HEAD, tenant-resolved, rate-limited
        "GET /api/v1/public/docs/spaces",
        "GET /api/v1/public/docs/spaces/{spaceKey}",
        "GET /api/v1/public/docs/spaces/{spaceKey}/navigation",
        "GET /api/v1/public/docs/spaces/{spaceKey}/pages/{slug}",
        "HEAD /api/v1/public/docs/spaces/{spaceKey}/pages/{slug}",
        "GET /api/v1/public/docs/attachments/{token}",
        "GET /api/v1/public/docs/spaces/{spaceKey}/search",
        "GET /api/v1/public/docs/robots.txt",
        "GET /api/v1/public/docs/sitemap.xml",
        "GET /api/v1/public/docs/spaces/{spaceKey}/sitemap.xml",
        "GET /api/v1/public/docs/spaces/{spaceKey}/pages/{slug}/html",
        "GET /api/v1/public/docs/spaces/{spaceKey}/pages/{slug}/highlights",
        "PUT /api/v1/public/docs/spaces/{spaceKey}/pages/{slug}/highlights",
        "GET /docs/{spaceKey}/{slug}",
        "GET /p/{spaceKey}/{slug}",
        // Shared page links (ADR-012): anonymous view of one published page, rate-limited
        "GET /api/v1/share/{token}",
        // Templar → Raavi server-to-server (tenant host); authorized by X-Templar-Api-Key in handler
        "GET /api/v1/integrations/templar/migrated-pages/resolve",
        "GET /api/v1/integrations/templar/migrated-pages/resolve-by-url",
        "POST /api/v1/integrations/templar/page-issue-links",
        // MCP Phase 11a: RFC 9728 metadata + OAuth challenge probe (tenant host only; disabled → 404)
        "GET /.well-known/oauth-protected-resource",
        "GET /.well-known/oauth-protected-resource/mcp",
        "GET /api/v1/mcp/oauth/protected-resource",
        "GET /api/v1/mcp/oauth/challenge",
        // MCP Phase 11b: OpenIddict authorize (session required at handler); token + discovery when OAuth enabled
        "GET /connect/authorize",
        "POST /connect/authorize",
        "POST /connect/token",
        "GET /.well-known/openid-configuration",
    ];

    private static bool IsAllowed(string verb, string pattern) =>
        AnonymousAllowList.Any(a => a == verb + " " + pattern || a == "* " + pattern);

    [Fact]
    public void Every_endpoint_requires_authorization_unless_it_is_on_the_reviewed_anonymous_list()
    {
        using var factory = new ApiFactory(fx);
        var source = factory.Services.GetRequiredService<EndpointDataSource>();
        var open = new List<string>();
        var total = 0;
        foreach (var endpoint in source.Endpoints.OfType<RouteEndpoint>())
        {
            var pattern = "/" + endpoint.RoutePattern.RawText?.TrimStart('/');
            var verbs = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"];
            total++;
            var secured = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any();
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            foreach (var verb in verbs)
            {
                if ((!secured || anonymous) && !IsAllowed(verb, pattern))
                {
                    open.Add($"{verb} {pattern}{(anonymous ? " [AllowAnonymous]" : " [no authorization metadata]")}");
                }
            }
        }

        output.WriteLine($"{total} endpoints checked");
        Assert.True(total > 100, "the endpoint list looks empty");
        Assert.True(open.Count == 0, "Endpoints without required authorization:\n" + string.Join("\n", open.Order()));
    }
}
