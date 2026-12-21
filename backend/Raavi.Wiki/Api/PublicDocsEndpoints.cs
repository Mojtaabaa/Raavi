using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Api;

public static class PublicDocsEndpoints
{
    public const string RateLimitPolicy = "PublicDocumentation";

    public static void MapPublicDocsEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("/public/docs")
            .RequireHostKind(RaaviHostKind.Tenant)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy);

        g.MapGet("/spaces", async (PublicDocumentationService svc, CancellationToken ct) =>
            (await svc.ListSpacesAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{spaceKey}", async (string spaceKey, PublicDocumentationService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetPortalConfigAsync(spaceKey, ct).ConfigureAwait(false)).ToHttp(dto =>
            {
                http.Response.Headers.ETag = $"\"pr{dto.PortalRevision}\"";
                return Results.Ok(dto);
            }));

        g.MapGet("/spaces/{spaceKey}/navigation", async (string spaceKey, PublicDocumentationService svc, CancellationToken ct) =>
            (await svc.GetNavigationAsync(spaceKey, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{spaceKey}/pages/{slug}", async (string spaceKey, string slug, string? previewToken, PublicDocumentationService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetPageAsync(spaceKey, slug, previewToken, ct).ConfigureAwait(false)).ToHttp(dto =>
            {
                http.Response.Headers.ETag = $"\"v{dto.VersionId:N}:pr{dto.PortalRevision}:s{dto.SettingsRevision}\"";
                http.Response.Headers.CacheControl = "public, max-age=60";
                return Results.Ok(dto);
            }));

        g.MapGet("/spaces/{spaceKey}/pages/{slug}/html", async (
                string spaceKey,
                string slug,
                string? previewToken,
                PublicDocumentationHtmlService html,
                HttpContext http,
                CancellationToken ct) =>
            {
                var origin = $"{http.Request.Scheme}://{http.Request.Host}";
                var pathBase = http.Request.PathBase.Value ?? string.Empty;
                return (await html.RenderPageHtmlAsync(spaceKey, slug, previewToken, origin, pathBase, ct).ConfigureAwait(false)).ToHttp(body =>
                {
                    http.Response.Headers.CacheControl = "public, max-age=60";
                    return Results.Content(body, "text/html; charset=utf-8");
                });
            });

        g.MapGet("/attachments/{token}", async (string token, PublicAttachmentTokenService svc, HttpContext http, CancellationToken ct) =>
        {
            var result = await svc.DownloadAsync(token, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                return result.Error!.ToProblem();
            }

            var file = result.Value;
            http.Response.Headers.CacheControl = "private, max-age=300";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; sandbox";
            var forceAttachment = string.Equals(http.Request.Query["disposition"], "attachment", StringComparison.OrdinalIgnoreCase);
            return !forceAttachment && file.Inline
                ? Results.File(file.Data, file.MediaType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue('"' + file.Sha256 + '"'))
                : Results.File(file.Data, file.MediaType == "application/pdf" ? file.MediaType : "application/octet-stream", fileDownloadName: file.FileName);
        });

        g.MapGet("/robots.txt", async (PublicDocumentationService svc, HttpContext http, CancellationToken ct) =>
            Results.Text(await svc.BuildRobotsTxtAsync(PublicDocsApiBase(http), ct).ConfigureAwait(false), "text/plain; charset=utf-8"));

        g.MapGet("/sitemap.xml", async (PublicDocumentationService svc, HttpContext http, CancellationToken ct) =>
            (await svc.BuildSitemapIndexXmlAsync(PublicDocsApiBase(http), ct).ConfigureAwait(false)).ToHttp(xml =>
            {
                http.Response.Headers.CacheControl = "public, max-age=300";
                return Results.Content(xml, "application/xml; charset=utf-8");
            }));

        g.MapGet("/spaces/{spaceKey}/sitemap.xml", async (string spaceKey, PublicDocumentationService svc, HttpContext http, CancellationToken ct) =>
            (await svc.BuildSitemapXmlAsync(spaceKey, SpaDocsBase(http), ct).ConfigureAwait(false)).ToHttp(xml =>
            {
                http.Response.Headers.CacheControl = "public, max-age=300";
                return Results.Content(xml, "application/xml; charset=utf-8");
            }));

        g.MapGet("/spaces/{spaceKey}/search", async (string spaceKey, string? q, int? limit, PublicSearchService svc, HttpContext http, CancellationToken ct) =>
            (await svc.SearchAsync(spaceKey, q, limit, ct).ConfigureAwait(false)).ToHttp(dto =>
            {
                http.Response.Headers.CacheControl = "private, no-store";
                return Results.Ok(dto);
            }));

        g.MapGet("/spaces/{spaceKey}/pages/{slug}/highlights", async (string spaceKey, string slug, PageHighlightService highlights, HttpContext http, CancellationToken ct) =>
        {
            var guestId = GuestHighlightCookie.Ensure(http);
            return (await highlights.GetForPublicGuestAsync(spaceKey, slug, guestId, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });

        g.MapPut("/spaces/{spaceKey}/pages/{slug}/highlights", async (string spaceKey, string slug, PutPageHighlightsRequest body, PageHighlightService highlights, HttpContext http, CancellationToken ct) =>
        {
            var guestId = GuestHighlightCookie.Ensure(http);
            return (await highlights.ReplaceForPublicGuestAsync(spaceKey, slug, guestId, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });

        g.MapMethods("/spaces/{spaceKey}/pages/{slug}", ["HEAD"], async (string spaceKey, string slug, PublicDocumentationService svc, HttpContext http, CancellationToken ct) =>
        {
            var result = await svc.GetPageAsync(spaceKey, slug, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                return result.Error!.ToProblem();
            }

            http.Response.Headers.ETag = $"\"v{result.Value.VersionId:N}:pr{result.Value.PortalRevision}:s{result.Value.SettingsRevision}\"";
            return Results.Ok();
        });
    }

    private static string PublicDocsApiBase(HttpContext http) =>
        $"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}/api/v1/public/docs";

    private static string SpaDocsBase(HttpContext http) =>
        $"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}";
}
