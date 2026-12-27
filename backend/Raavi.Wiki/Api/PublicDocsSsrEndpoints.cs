using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Api;

public static class PublicDocsSsrEndpoints
{
    public static void MapPublicDocsSsrEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var anon = app.MapGroup("")
            .RequireHostKind(RaaviHostKind.Tenant)
            .AllowAnonymous()
            .RequireRateLimiting(PublicDocsEndpoints.RateLimitPolicy);

        anon.MapGet("/docs/{spaceKey}/{slug}", (string spaceKey, string slug, string? previewToken, PublicDocumentationHtmlService html, HttpContext http, CancellationToken ct) =>
            RenderPublicPageHtmlAsync(spaceKey, slug, previewToken, html, http, ct));

        anon.MapGet("/p/{spaceKey}/{slug}", (string spaceKey, string slug, string? previewToken, PublicDocumentationHtmlService html, HttpContext http, CancellationToken ct) =>
            RenderPublicPageHtmlAsync(spaceKey, slug, previewToken, html, http, ct));
    }

    private static async Task<IResult> RenderPublicPageHtmlAsync(
        string spaceKey,
        string slug,
        string? previewToken,
        PublicDocumentationHtmlService html,
        HttpContext http,
        CancellationToken ct)
    {
        var origin = $"{http.Request.Scheme}://{http.Request.Host}";
        var pathBase = http.Request.PathBase.Value ?? string.Empty;
        var result = await html.RenderPageHtmlAsync(spaceKey, slug, previewToken, origin, pathBase, ct).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return result.Error!.ToProblem();
        }

        http.Response.Headers.CacheControl = "public, max-age=60";
        return Results.Content(result.Value, "text/html; charset=utf-8");
    }
}