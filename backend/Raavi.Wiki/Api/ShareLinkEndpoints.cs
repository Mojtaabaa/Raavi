using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Api;

public static class ShareLinkEndpoints
{
    public const string RateLimitPolicy = "ShareLink";

    public static void MapShareLinkEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/share/{token}", async (string token, ShareLinkService svc, CancellationToken ct) =>
                (await svc.ResolveTokenAsync(token, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireHostKind(RaaviHostKind.Tenant)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy);
    }
}