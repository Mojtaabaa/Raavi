using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Features;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.Api;

/// <summary>Wiki core REST API (docs/api/WIKI_API.md). Tenant host only; every handler authorizes through the wiki authorizer.</summary>
public static class WikiEndpoints
{
    /// <summary>Server-rendered HTML names attachments by absolute path; a path-addressed workspace (ADR-045) needs its prefix in front.</summary>
    private static string WithPathBase(string html, HttpContext http) =>
        http.Request.PathBase.HasValue ? html.Replace("=\"/api/v1/attachments/", $"=\"{http.Request.PathBase}/api/v1/attachments/", StringComparison.Ordinal) : html;

    public static void MapWikiEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapLegacyWikiAiPromptEndpoints();
        var g = api.MapGroup("").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser).RequireRaaviFeature(RaaviFeatures.Wiki);

        // ── Spaces ─────────────────────────────────────────────────────────────────────────────
        g.MapGet("/spaces", async (bool? includeArchived, string? scope, SpaceService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListAsync(includeArchived == true, scope == "administration", ct).ConfigureAwait(false)));

        g.MapPost("/spaces", async (CreateSpaceRequest body, SpaceService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(s =>
            {
                ETags.Set(http.Response, s.Revision);
                return Results.Created($"/api/v1/spaces/{s.Key}", s);
            }));

        g.MapGet("/spaces/{key}", async (string key, SpaceService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetAsync(key, ct).ConfigureAwait(false)).ToHttp(s => ETags.OkWithETag(http, s, s.Revision)));

        g.MapMethods("/spaces/{key}", ["PATCH", "PUT"], async (string key, UpdateSpaceRequest body, SpaceService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.UpdateAsync(key, rev, body, ct), s => s.Revision).ConfigureAwait(false));

        g.MapPost("/spaces/{key}/archive", async (string key, SpaceService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetArchivedAsync(key, rev, true, ct), s => s.Revision).ConfigureAwait(false));

        g.MapPost("/spaces/{key}/restore", async (string key, SpaceService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetArchivedAsync(key, rev, false, ct), s => s.Revision).ConfigureAwait(false));

        g.MapGet("/spaces/{key}/permissions", async (string key, SpaceService svc, CancellationToken ct) =>
            (await svc.GetPermissionsAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/spaces/{key}/permissions", async (string key, ReplaceGrantsRequest body, SpaceService svc, CancellationToken ct) =>
            (await svc.ReplacePermissionsAsync(key, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/tree", async (string key, Guid? parentId, PageService svc, CancellationToken ct) =>
            (await svc.TreeAsync(key, parentId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/recent", async (string key, int? limit, DiscoveryService svc, CancellationToken ct) =>
            (await svc.RecentInSpaceAsync(key, limit ?? 10, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/activity", async (string key, int? limit, DiscoveryService svc, CancellationToken ct) =>
            (await svc.ActivityAsync(key, limit ?? 30, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/content", async (string key, CreatePageRequest body, PageService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(p =>
            {
                ETags.Set(http.Response, p.Revision);
                return Results.Created($"/api/v1/content/{p.Id}", p);
            }));

        g.MapGet("/spaces/{key}/confluence-import", async (string key, ConfluencePageImportService svc, CancellationToken ct) =>
            (await svc.OptionsAsync(key, ct).ConfigureAwait(false)).ToHttp(o => Results.Ok(o)));

        g.MapPost("/spaces/{key}/confluence-import", async (string key, ConfluenceImportPageRequest body, Guid? parentId, ConfluencePageImportService svc, CancellationToken ct) =>
            (await svc.ImportAsync(key, parentId, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/confluence", async (Guid id, bool probe, string? token, ConfluencePageSyncService svc, CancellationToken ct) =>
            (await svc.GetLinkAsync(id, probe, token, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/content/{id:guid}/confluence/sync", async (Guid id, ConfluencePageSyncRequest body, ConfluencePageSyncService svc, CancellationToken ct) =>
            (await svc.SyncAsync(id, body.Token, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/confluence/resolve-page", async (ResolveConfluencePageRequest body, ConfluencePageSyncService svc, CancellationToken ct) =>
            (await svc.ResolveByUrlAsync(body.PageUrl, body.Token, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/file-import", async (string key, IFormFile file, Guid? parentId, FilePageImportService svc, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return (await svc.ImportAsync(key, parentId, file.FileName, stream, file.Length, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
            })
            .WithMetadata(
                new RequestSizeLimitAttribute(DocumentFileImporter.MaxBytes),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = DocumentFileImporter.MaxBytes })
            .DisableAntiforgery();

        g.MapPost("/spaces/{key}/web-import/preview", async (string key, WebImportPreviewUrlRequest body, Guid? parentId, WebImportService svc, CancellationToken ct) =>
            (await svc.PreviewAsync(key, parentId, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/web-import/previews/{previewId:guid}/ai", async (string key, Guid previewId, WebImportAiRequest body, int revision, WebImportService svc, CancellationToken ct) =>
            (await svc.ApplyAiAsync(key, previewId, revision, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/web-import/commit", async (string key, WebImportCreateRequest body, WebImportService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(p =>
            {
                ETags.Set(http.Response, p.Revision);
                return Results.Created($"/api/v1/content/{p.Id}", p);
            }));

        g.MapGet("/web-import/previews/{previewId:guid}/images/{orderIndex:int}", async (Guid previewId, int orderIndex, WebImportService svc, CancellationToken ct) =>
        {
            var img = await svc.GetStagedImageAsync(previewId, orderIndex, ct).ConfigureAwait(false);
            return img.ToHttp(b => Results.File(b.Data, b.MediaType));
        }).RequireAuthorization();

        g.MapGet("/spaces/{key}/templates", async (string key, TemplateService svc, CancellationToken ct) =>
            (await svc.ListForSpaceAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/templates", async (string key, TemplateRequest body, TemplateService svc, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(t => Results.Created($"/api/v1/templates/{t.Id}", t)));

        g.MapGet("/spaces/{key}/page-fields", async (string key, PageCustomFieldService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetSchemaAsync(key, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision)));

        g.MapPut("/spaces/{key}/page-fields", async (string key, SpacePageFieldSchemaRequest body, PageCustomFieldService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateSchemaAsync(key, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapPost("/spaces/{key}/page-requests", async (string key, SubmitPageRequestBody body, PageCustomFieldService svc, PageRequestFollowUpService followUp, CancellationToken ct) =>
            (await svc.SubmitPageRequestAsync(key, body, followUp, ct).ConfigureAwait(false)).ToHttp(r => Results.Created($"/api/v1/content/{r.Page.Id}", r)));

        g.MapGet("/spaces/{key}/request-playbooks", async (string key, RequestPlaybookService svc, CancellationToken ct) =>
            (await svc.ListAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/request-playbooks", async (string key, RequestPlaybookWrite body, RequestPlaybookService svc, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(p => Results.Created($"/api/v1/spaces/{Uri.EscapeDataString(key)}/request-playbooks/{p.Id:D}", p)));

        g.MapPut("/spaces/{key}/request-playbooks/{id:guid}", async (string key, Guid id, RequestPlaybookWrite body, RequestPlaybookService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(key, id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapDelete("/spaces/{key}/request-playbooks/{id:guid}", async (string key, Guid id, RequestPlaybookService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(key, id, ct).ConfigureAwait(false)).ToHttp());

        // ── Space Shortcuts ────────────────────────────────────────────────────────────────────
        g.MapGet("/spaces/{key}/shortcuts", async (string key, SpaceShortcutService svc, CancellationToken ct) =>
            (await svc.GetAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/spaces/{key}/shortcuts", async (string key, IReadOnlyList<UpsertShortcutItem> body, SpaceShortcutService svc, CancellationToken ct) =>
            (await svc.ReplaceAsync(key, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // ── Blog Posts ─────────────────────────────────────────────────────────────────────────
        g.MapGet("/spaces/{key}/blog", async (string key, int? page, int? pageSize, BlogService svc, CancellationToken ct) =>
            (await svc.ListAsync(key, page ?? 1, pageSize ?? 20, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/blog", async (string key, CreateBlogPostRequest body, BlogService svc, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(p => Results.Created($"/api/v1/blog/{p.Id}", p)));

        g.MapGet("/blog/{id:guid}", async (Guid id, BlogService svc, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // ── Smart Link Unfurl ──────────────────────────────────────────────────────────────────
        g.MapGet("/content/unfurl", async (string url, UnfurlService svc, CancellationToken ct) =>
            Results.Ok(await svc.UnfurlAsync(url, ct).ConfigureAwait(false)));

        // ── Content ────────────────────────────────────────────────────────────────────────────
        g.MapGet("/content/{id:guid}", async (Guid id, PageService svc, AnalyticsService analytics, Raavi.Application.Abstractions.Tenancy.ITenantContext tenant, HttpContext http, CancellationToken ct) =>
        {
            var result = await svc.GetAsync(id, ct).ConfigureAwait(false);
            if (result.IsSuccess && tenant.IsResolved)
            {
                // Fire-and-forget: must not use the request cancellation token (the HTTP request may end first).
                _ = analytics.RecordViewAsync(id, tenant.Tenant.TenantId, tenant.Tenant.Code, CancellationToken.None);
            }

            return result.ToHttp(p => ETags.OkWithETag(http, p, p.Revision));
        });

        // ── Page Analytics ─────────────────────────────────────────────────────────────────────
        g.MapGet("/content/{id:guid}/analytics", async (Guid id, AnalyticsService svc, CancellationToken ct) =>
            (await svc.GetPageSummaryAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/analytics/popular", async (string key, int? days, AnalyticsService svc, CancellationToken ct) =>
            (await svc.PopularPagesAsync(key, days ?? 30, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/quality", async (string key, int? take, Raavi.Application.Abstractions.Content.IKnowledgeMaintenanceScanner scanner, SpaceQualityTrendService trends, SpaceService spaces, CancellationToken ct) =>
        {
            if (await spaces.LoadAsync(key, requireView: true, ct).ConfigureAwait(false) is null)
            {
                return Results.NotFound();
            }

            var suggestions = await scanner.ScanForSpaceAsync(key, take ?? 30, ct).ConfigureAwait(false);
            await trends.RecordFromSuggestionsAsync(key, suggestions, ct).ConfigureAwait(false);
            return Results.Ok(suggestions);
        });

        g.MapGet("/spaces/{key}/quality/trends", async (string key, int? days, SpaceQualityTrendService trends, CancellationToken ct) =>
            (await trends.GetTrendAsync(key, days ?? 30, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/content/{id:guid}/governance", async (Guid id, UpdateGovernanceRequest body, PageService svc, HttpContext http, CancellationToken ct) =>
            (await svc.UpdateGovernanceAsync(id, body, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision)));

        g.MapGet("/content/{id:guid}/custom-fields", async (Guid id, PageCustomFieldService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetValuesAsync(id, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision)));

        g.MapPut("/content/{id:guid}/custom-fields", async (Guid id, ContentCustomFieldsRequest body, PageCustomFieldService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateValuesAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapGet("/content/review-due", async (Guid? ownerUserId, int? take, PageService svc, CancellationToken ct) =>
            Results.Ok(await svc.ReviewDueAsync(ownerUserId, take ?? 50, ct).ConfigureAwait(false)));

        g.MapGet("/content/{id:guid}/relationships", async (Guid id, KnowledgeRelationshipService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/graph", async (Guid id, int? depth, KnowledgeRelationshipService svc, CancellationToken ct) =>
            (await svc.GetGraphAsync(id, depth, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/knowledge-records", async (string kind, string? spaceKey, string? lifecycleStatus, int? skip, int? take, KnowledgeRecordRegisterService svc, CancellationToken ct) =>
            (await svc.ListAsync(kind, spaceKey, lifecycleStatus, skip, take, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/content/{id:guid}/relationships", async (Guid id, CreateKnowledgeRelationshipRequest body, KnowledgeRelationshipService svc, CancellationToken ct) =>
            (await svc.CreateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(r => Results.Created($"/api/v1/content/{id}/relationships/{r.Id}", r)));

        g.MapDelete("/content/{id:guid}/relationships/{relationshipId:guid}", async (Guid id, Guid relationshipId, KnowledgeRelationshipService svc, CancellationToken ct) =>
            (await svc.RemoveAsync(id, relationshipId, ct).ConfigureAwait(false)).ToHttp());

        g.MapPut("/content/{id:guid}", async (Guid id, UpdatePageRequest body, PageService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.UpdateAsync(id, rev, body, ct), p => p.Revision).ConfigureAwait(false));

        g.MapPost("/content/{id:guid}/move", async (Guid id, MovePageRequest body, PageService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.MoveAsync(id, rev, body, ct), p => p.Revision).ConfigureAwait(false));

        g.MapPost("/content/{id:guid}/archive", async (Guid id, PageService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetArchivedAsync(id, rev, true, ct), p => p.Revision).ConfigureAwait(false));

        g.MapPost("/content/{id:guid}/unarchive", async (Guid id, PageService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetArchivedAsync(id, rev, false, ct), p => p.Revision).ConfigureAwait(false));

        g.MapDelete("/content/{id:guid}", async (Guid id, PageService svc, HttpContext http, CancellationToken ct) =>
        {
            var rev = ETags.RequireIfMatch(http.Request);
            return rev.IsSuccess ? (await svc.TrashAsync(id, rev.Value, ct).ConfigureAwait(false)).ToHttp() : rev.Error!.ToProblem();
        });

        g.MapGet("/content/{id:guid}/versions", async (Guid id, PageService svc, CancellationToken ct) =>
            (await svc.VersionsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/restrictions", async (Guid id, PageService svc, CancellationToken ct) =>
            (await svc.GetRestrictionsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/content/{id:guid}/restrictions", async (Guid id, ReplaceRestrictionsRequest body, PageService svc, CancellationToken ct) =>
            (await svc.ReplaceRestrictionsAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/grants", async (Guid id, PageService svc, CancellationToken ct) =>
            (await svc.GetContentGrantsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/content/{id:guid}/grants", async (Guid id, ReplaceGrantsRequest body, PageService svc, CancellationToken ct) =>
            (await svc.ReplaceContentGrantsAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/share-links", async (Guid id, ShareLinkService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/content/{id:guid}/share-links", async (Guid id, CreateShareLinkRequest body, ShareLinkService svc, CancellationToken ct) =>
            (await svc.CreateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(r => Results.Ok(r)));

        g.MapDelete("/content/{id:guid}/share-links/{linkId:guid}", async (Guid id, Guid linkId, ShareLinkService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, linkId, ct).ConfigureAwait(false)).ToHttp());

        g.MapPost("/content/{id:guid}/labels", async (Guid id, LabelRequest body, PageService svc, CancellationToken ct) =>
            (await svc.AddLabelAsync(id, body.Name, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/content/{id:guid}/labels/{name}", async (Guid id, string name, PageService svc, CancellationToken ct) =>
            (await svc.RemoveLabelAsync(id, name, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // ── Full-text search (7c) ──────────────────────────────────────────────────────────────────
        g.MapGet("/search", async (
            string? q,
            string? spaces,
            int? page,
            int? pageSize,
            Guid? authorId,
            DateTimeOffset? updatedAfter,
            DateTimeOffset? updatedBefore,
            string? contentType,
            string? labels,
            [Microsoft.AspNetCore.Mvc.FromQuery(Name = "cf")] string[]? customFields,
            Guid? taskCategory,
            WikiSearchService svc,
            CancellationToken ct) =>
        {
            var spaceList = spaces?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
            var cf = ParseCustomFieldFilters(customFields);
            SearchFacets? facets = null;
            if (authorId.HasValue || updatedAfter.HasValue || updatedBefore.HasValue || contentType is not null || labels is not null || cf is { Count: > 0 })
            {
                var labelList = labels?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                facets = new SearchFacets(authorId, updatedAfter, updatedBefore, contentType, labelList, cf);
            }

            return Results.Ok(await svc.SearchAsync(q ?? string.Empty, spaceList, page ?? 1, pageSize ?? 20, facets, taskCategory, ct).ConfigureAwait(false));
        });

        static IReadOnlyList<CustomFieldFilter>? ParseCustomFieldFilters(string[]? raw)
        {
            if (raw is not { Length: > 0 })
            {
                return null;
            }

            var list = new List<CustomFieldFilter>();
            foreach (var item in raw)
            {
                if (string.IsNullOrWhiteSpace(item))
                {
                    continue;
                }

                var sep = item.IndexOf(':');
                if (sep <= 0)
                {
                    continue;
                }

                var id = item[..sep].Trim();
                if (id.Length is 0 or > 32 || id.Any(ch => !(char.IsLetterOrDigit(ch) || ch is '-' or '_')))
                {
                    continue;
                }

                list.Add(new CustomFieldFilter(id, item[(sep + 1)..]));
            }

            return list.Count == 0 ? null : list;
        }

        g.MapGet("/quick-find", async (string? q, int? limit, DiscoveryService svc, CancellationToken ct) =>
            Results.Ok(await svc.QuickFindAsync(q ?? string.Empty, limit ?? 10, ct).ConfigureAwait(false)));

        g.MapGet("/labels", async (string? prefix, DiscoveryService svc, CancellationToken ct) =>
            Results.Ok(await svc.SuggestLabelsAsync(prefix ?? string.Empty, ct).ConfigureAwait(false)));

        g.MapGet("/labels/search", async (string? tags, string? tagMode, bool? includeDescendants, string? spaceKey, int? skip, int? take, LabelService svc, CancellationToken ct) =>
            (await svc.SearchPagesAsync(new LabelSearchRequest(tags, tagMode, includeDescendants ?? false, spaceKey, skip ?? 0, take ?? 50), ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/labels/{name}", async (string name, LabelService svc, CancellationToken ct) =>
            (await svc.GetBySlugAsync(name, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/labels/{name}/content", async (string name, string? tagMode, bool? includeDescendants, string? spaceKey, int? skip, int? take, LabelService labels, DiscoveryService discovery, CancellationToken ct) =>
        {
            if (tagMode is null && includeDescendants is not true && spaceKey is null && skip is null)
            {
                return Results.Ok(await discovery.ContentWithLabelAsync(name, ct).ConfigureAwait(false));
            }

            return (await labels.SearchPagesAsync(new LabelSearchRequest(name, tagMode, includeDescendants ?? false, spaceKey, skip ?? 0, take ?? 50), ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });

        g.MapGet("/content/{id:guid}/label-suggestions", async (Guid id, Raavi.Application.Abstractions.Content.ILabelSuggestionProvider suggestions, CancellationToken ct) =>
            Results.Ok(await suggestions.SuggestAsync(id, ct).ConfigureAwait(false)));

        g.MapGet("/admin/labels", async (string? q, bool? archived, Guid? parentId, string? sort, int? skip, int? take, LabelService svc, CancellationToken ct) =>
            (await svc.AdminListAsync(q, archived, parentId, sort, skip ?? 0, take ?? 50, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/labels", async (LabelWriteRequest body, LabelService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPut("/admin/labels/{id:guid}", async (Guid id, LabelWriteRequest body, LabelService svc, CancellationToken ct) =>
            (await svc.UpdateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/labels/{id:guid}/move", async (Guid id, LabelMoveRequest body, LabelService svc, CancellationToken ct) =>
            (await svc.MoveAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/labels/{id:guid}/archive", async (Guid id, LabelService svc, CancellationToken ct) =>
            (await svc.ArchiveAsync(id, restore: false, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/labels/{id:guid}/restore", async (Guid id, LabelService svc, CancellationToken ct) =>
            (await svc.ArchiveAsync(id, restore: true, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapDelete("/admin/labels/{id:guid}", async (Guid id, LabelService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp())
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/labels/merge/preview", async (LabelMergeRequest body, LabelService svc, CancellationToken ct) =>
            (await svc.PreviewMergeAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/labels/merge", async (LabelMergeRequest body, LabelService svc, CancellationToken ct) =>
            (await svc.MergeAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("/admin/labels/analytics", async (LabelService svc, CancellationToken ct) =>
            (await svc.AnalyticsAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("/admin/knowledge-maintenance", async (int? take, Raavi.Application.Abstractions.Content.IKnowledgeMaintenanceScanner scanner, CancellationToken ct) =>
            Results.Ok(await scanner.ScanAsync(take ?? 50, ct).ConfigureAwait(false)))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/knowledge-records/backfill", async (KnowledgeRecordRegisterService svc, CancellationToken ct) =>
            (await svc.BackfillRecordKindsAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapPost("/admin/label-relationships/backfill", async (LabelKnowledgeRelationshipSync svc, CancellationToken ct) =>
            (await svc.BackfillAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("/activity", async (int? limit, DiscoveryService svc, CancellationToken ct) =>
            (await svc.ActivityAsync(null, limit ?? 30, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/activity/stats", async (int? days, DiscoveryService svc, CancellationToken ct) =>
            Results.Ok(await svc.ActivityStatsAsync(days ?? 30, ct).ConfigureAwait(false)));

        // Workspace administrators: the complete, searchable activity log.
        g.MapGet("/tenant/activity-log", async (string? q, string? kind, string? space, DateTimeOffset? from, DateTimeOffset? to, Guid? actor, int? skip, int? take, DiscoveryService svc, CancellationToken ct) =>
            Results.Ok(await svc.ActivityLogAsync(q, kind, space, from, to, actor, skip ?? 0, take ?? 50, ct).ConfigureAwait(false)))
            .RequireAuthorization(RaaviPolicies.TenantAdministrator);

        // ── Editor & attachments (Phase 4) ─────────────────────────────────────────────────────
        g.MapGet("/editor/schema", () => Results.Ok(EditorService.Schema()));
        g.MapGet("/editor/link-rewrites", async (LinkPathRewriteCatalog catalog, CancellationToken ct) =>
            Results.Ok((await catalog.RulesAsync(ct).ConfigureAwait(false))
                .Select(r => new { prefix = r.Prefix, baseUrl = r.BaseUrl })));

        g.MapGet("/content/{id:guid}/html", async (Guid id, EditorService svc, HttpContext http, CancellationToken ct) =>
            (await svc.RenderAsync(id, ct).ConfigureAwait(false)).ToHttp(html => Results.Ok(new { html = WithPathBase(html, http) })));

        g.MapGet("/content/{id:guid}/excerpt", async (Guid id, EditorService svc, CancellationToken ct) =>
            (await svc.RenderExcerptAsync(id, ct).ConfigureAwait(false)).ToHttp(dto =>
                dto is null ? Results.NotFound() : Results.Ok(new { pageId = dto.PageId, title = dto.Title, html = dto.Html })));

        g.MapGet("/content/search-titles", async (string? q, int? limit, EditorService svc, CancellationToken ct) =>
            (await svc.SearchTitlesAsync(q ?? string.Empty, limit ?? 10, ct).ConfigureAwait(false))
                .ToHttp(items => Results.Ok(items.Select(i => new { id = i.Id, title = i.Title, spaceKey = i.SpaceKey }))));

        g.MapGet("/content/{id:guid}/attachments", async (Guid id, AttachmentService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // Antiforgery is enforced by the Raavi middleware (X-XSRF-TOKEN header) for every unsafe request.
        g.MapPost("/content/{id:guid}/attachments", async (Guid id, IFormFile file, AttachmentService svc, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            return (await svc.UploadAsync(id, file.FileName, stream, file.Length, ct).ConfigureAwait(false)).ToHttp(a => Results.Created($"/api/v1/attachments/{a.Id}", a));
        }).DisableAntiforgery();

        g.MapGet("/attachments/{id:guid}", async (Guid id, AttachmentService svc, HttpContext http, CancellationToken ct) =>
        {
            var result = await svc.DownloadAsync(id, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                return result.Error!.ToProblem();
            }

            var file = result.Value;
            http.Response.Headers.CacheControl = "private, max-age=300";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; sandbox";
            var inline = Domain.Attachment.SupportsInlineBrowserDisplay(file.MediaType);
            return inline
                ? Results.File(file.Data, file.MediaType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue('"' + file.Sha256 + '"'))
                : Results.File(file.Data, "application/octet-stream", fileDownloadName: file.FileName);
        });

        // Preview: always serves inline (images/PDFs are viewable in browser).
        g.MapGet("/attachments/{id:guid}/preview", async (Guid id, AttachmentService svc, HttpContext http, CancellationToken ct) =>
        {
            var result = await svc.DownloadAsync(id, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                return result.Error!.ToProblem();
            }

            var file = result.Value;
            http.Response.Headers.CacheControl = "private, max-age=600";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; sandbox";
            var serveType = Domain.Attachment.GetPreviewServeType(file.MediaType);
            return Results.File(file.Data, serveType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue('"' + file.Sha256 + '"'));
        });
        g.MapGet("/attachments/{id:guid}/preview/office", async (Guid id, AttachmentService svc, HttpContext http, CancellationToken ct) =>
        {
            var result = await svc.DownloadAsync(id, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                return result.Error!.ToProblem();
            }

            var file = result.Value;
            var html = OfficeAttachmentPreview.RenderHtml(file.Data, file.FileName);
            if (!html.IsSuccess)
            {
                return html.Error!.ToProblem();
            }

            http.Response.Headers.CacheControl = "private, max-age=300";
            http.Response.Headers.ContentSecurityPolicy = OfficeAttachmentPreview.PreviewContentSecurityPolicy;
            return Results.Content(html.Value, "text/html; charset=utf-8");
        });

        // Quota: how many bytes the tenant has used and the configured limit.
        g.MapGet("/attachments/quota", async (AttachmentService svc, CancellationToken ct) =>
        {
            var (used, limit) = await svc.GetQuotaAsync(ct).ConfigureAwait(false);
            return Results.Ok(new { usedBytes = used, limitBytes = limit });
        });

        // ── Drafts, publishing, history, trash (Phase 5) ─────────────────────────────────────────
        g.MapGet("/content/{id:guid}/draft", async (Guid id, PublishingService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetDraftAsync(id, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision)));

        g.MapPut("/content/{id:guid}/draft", async (Guid id, SaveDraftRequest body, PublishingService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SaveDraftAsync(id, rev, body, ct), d => d.Revision).ConfigureAwait(false));

        g.MapDelete("/content/{id:guid}/draft", async (Guid id, PublishingService svc, CancellationToken ct) =>
            (await svc.DiscardDraftAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPost("/content/{id:guid}/publish", async (Guid id, PublishRequestBody body, PublishingService svc, HttpContext http, CancellationToken ct) =>
        {
            var rev = ETags.RequireIfMatch(http.Request);
            return rev.IsSuccess ? (await svc.PublishAsync(id, rev.Value, body, ct).ConfigureAwait(false)).ToHttp(r => ETags.OkWithETag(http, r, r.Page.Revision)) : rev.Error!.ToProblem();
        });

        g.MapDelete("/content/{id:guid}/schedule", async (Guid id, PublishingService svc, CancellationToken ct) =>
            (await svc.CancelScheduleAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/versions/{number:int}", async (Guid id, int number, PublishingService svc, CancellationToken ct) =>
            (await svc.GetVersionAsync(id, number, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/diff", async (Guid id, int from, string to, PublishingService svc, CancellationToken ct) =>
            (await svc.DiffAsync(id, from, to, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/content/{id:guid}/versions/{number:int}/restore", async (Guid id, int number, PublishingService svc, HttpContext http, CancellationToken ct) =>
        {
            var rev = ETags.RequireIfMatch(http.Request);
            return rev.IsSuccess ? (await svc.RestoreVersionAsync(id, number, rev.Value, ct).ConfigureAwait(false)).ToHttp(r => ETags.OkWithETag(http, r, r.Page.Revision)) : rev.Error!.ToProblem();
        });

        g.MapGet("/spaces/{key}/publish-requests", async (string key, bool? pending, PublishingService svc, CancellationToken ct) =>
            (await svc.ListRequestsAsync(key, pending ?? true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/publish-requests/{id:guid}/approve", async (Guid id, DecisionRequest body, PublishingService svc, CancellationToken ct) =>
            (await svc.DecideAsync(id, true, body.Comment, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/publish-requests/{id:guid}/reject", async (Guid id, DecisionRequest body, PublishingService svc, CancellationToken ct) =>
            (await svc.DecideAsync(id, false, body.Comment, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/spaces/{key}/publishing", async (string key, SpacePublishingRequest body, PublishingService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetApprovalRequiredAsync(key, rev, body.RequireApproval, ct), s => s.Revision).ConfigureAwait(false));

        g.MapPut("/spaces/{key}/page-sidebar", async (string key, SpacePageSidebarRequest body, SpaceService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetPageSidebarAsync(key, rev, body, ct), s => s.Revision).ConfigureAwait(false));

        g.MapPut("/spaces/{key}/presentation", async (string key, SpacePresentationRequest body, SpaceService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.SetPresentationAsync(key, rev, body, ct), s => s.Revision).ConfigureAwait(false));

        g.MapGet("/spaces/{key}/trash", async (string key, PublishingService svc, CancellationToken ct) =>
            (await svc.TrashAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/content/{id:guid}/restore-from-trash", async (Guid id, PublishingService svc, CancellationToken ct) =>
            (await svc.RestoreFromTrashAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/content/{id:guid}/purge", async (Guid id, PublishingService svc, CancellationToken ct) =>
            (await svc.PurgeAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/me/saved-searches", async (SavedSearchService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPut("/me/saved-searches", async (PutSavedSearchRequest body, SavedSearchService svc, CancellationToken ct) =>
            (await svc.PutAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/me/saved-searches/{id:guid}", async (Guid id, SavedSearchService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/me/drafts", async (PublishingService svc, CancellationToken ct) => Results.Ok(await svc.MyDraftsAsync(ct).ConfigureAwait(false)));

        g.MapGet("/me/favorites", async (UserFavoritesService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetMineAsync(ct).ConfigureAwait(false)));

        g.MapGet("/me/home-layout", async (HomeLayoutService svc, CancellationToken ct) =>
        {
            var dto = await svc.GetMineAsync(ct).ConfigureAwait(false);
            return Results.Ok(new { widgets = dto.Widgets });
        });

        g.MapPut("/me/home-layout", async (PutHomeLayoutRequest body, HomeLayoutService svc, CancellationToken ct) =>
            (await svc.PutAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Ok(new { widgets = d.Widgets })));

        g.MapPut("/me/home-layout/merge", async (MergeHomeLayoutRequest body, HomeLayoutService svc, CancellationToken ct) =>
            (await svc.MergeFromClientAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Ok(new { widgets = d.Widgets })));

        g.MapGet("/me/captures", async (QuickCaptureService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPost("/me/captures", async (AddQuickCaptureRequest body, QuickCaptureService svc, CancellationToken ct) =>
            (await svc.AddAsync(body, ct).ConfigureAwait(false)).ToHttp(r => Results.Ok(r)));

        g.MapDelete("/me/captures/{id:guid}", async (Guid id, QuickCaptureService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPut("/me/captures/merge", async (MergeQuickCapturesRequest body, QuickCaptureService svc, CancellationToken ct) =>
            (await svc.MergeFromClientAsync(body, ct).ConfigureAwait(false)).ToHttp(n => Results.Ok(new { merged = n })));

        g.MapGet("/me/recent-pages", async (RecentPageService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPost("/content/{id:guid}/recent-visit", async (Guid id, RecentPageService svc, CancellationToken ct) =>
            (await svc.TouchAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPut("/me/recent-pages/merge", async (MergeRecentPagesRequest body, RecentPageService svc, CancellationToken ct) =>
            (await svc.MergeFromClientAsync(body, ct).ConfigureAwait(false)).ToHttp(n => Results.Ok(new { merged = n })));

        g.MapGet("/me/collections", async (UserCollectionService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPost("/me/collections", async (CreateUserCollectionRequest body, UserCollectionService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(c => Results.Created($"/api/v1/me/collections/{c.Id}", c)));

        g.MapGet("/me/collections/{id:guid}", async (Guid id, UserCollectionService svc, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/me/collections/{id:guid}", async (Guid id, RenameUserCollectionRequest body, UserCollectionService svc, CancellationToken ct) =>
            (await svc.RenameAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/me/collections/{id:guid}", async (Guid id, UserCollectionService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPost("/me/collections/{id:guid}/items", async (Guid id, AddCollectionItemRequest body, UserCollectionService svc, CancellationToken ct) =>
            (await svc.AddItemAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/me/collections/{collectionId:guid}/items/{itemId:guid}", async (Guid collectionId, Guid itemId, UserCollectionService svc, CancellationToken ct) =>
            (await svc.RemoveItemAsync(collectionId, itemId, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/me/collections/{id:guid}/shares", async (Guid id, UserCollectionService svc, CancellationToken ct) =>
            (await svc.ListSharesAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/me/collections/{id:guid}/shares", async (Guid id, SetCollectionSharesRequest body, UserCollectionService svc, CancellationToken ct) =>
            (await svc.SetSharesAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/me/favorite-pages", async (PageFavoriteService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPut("/content/{id:guid}/favorite", async (Guid id, bool? on, PageFavoriteService svc, CancellationToken ct) =>
            (await svc.SetFavoriteAsync(id, on != false, ct).ConfigureAwait(false)).ToHttp(f => Results.Ok(new { favorited = f })));

        g.MapDelete("/content/{id:guid}/favorite", async (Guid id, PageFavoriteService svc, CancellationToken ct) =>
            (await svc.SetFavoriteAsync(id, false, ct).ConfigureAwait(false)).ToHttp(f => Results.Ok(new { favorited = f })));

        g.MapPut("/me/favorite-pages/merge", async (MergeFavoritePagesRequest body, PageFavoriteService svc, CancellationToken ct) =>
            (await svc.MergeFromClientAsync(body.ContentIds ?? [], ct).ConfigureAwait(false)).ToHttp(n => Results.Ok(new { merged = n })));

        g.MapGet("/content/{id:guid}/highlights", async (Guid id, PageHighlightService svc, CancellationToken ct) =>
            (await svc.GetForMemberAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/content/{id:guid}/highlights", async (Guid id, PutPageHighlightsRequest body, PageHighlightService svc, CancellationToken ct) =>
            (await svc.ReplaceForMemberAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/me/highlights/merge-guest", async (PageHighlightService svc, HttpContext http, CancellationToken ct) =>
        {
            if (!GuestHighlightCookie.TryRead(http, out var guestId))
            {
                return Results.Ok(new MergeGuestHighlightsResultDto(0, 0));
            }

            return (await svc.MergeGuestAsync(guestId, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });

        // ── Templates ──────────────────────────────────────────────────────────────────────────
        g.MapGet("/templates", async (TemplateService svc, CancellationToken ct) => Results.Ok(await svc.ListGlobalAsync(ct).ConfigureAwait(false)));

        g.MapPost("/templates", async (TemplateRequest body, TemplateService svc, CancellationToken ct) =>
            (await svc.CreateAsync(null, body, ct).ConfigureAwait(false)).ToHttp(t => Results.Created($"/api/v1/templates/{t.Id}", t)));

        g.MapGet("/templates/{id:guid}", async (Guid id, TemplateService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(t => ETags.OkWithETag(http, t, t.Revision)));

        g.MapPut("/templates/{id:guid}", async (Guid id, TemplateRequest body, TemplateService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.UpdateAsync(id, rev, body, ct), t => t.Revision).ConfigureAwait(false));

        g.MapDelete("/templates/{id:guid}", async (Guid id, TemplateService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/templates/{id:guid}/revisions", async (Guid id, TemplateService svc, CancellationToken ct) =>
            (await svc.ListRevisionsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/templates/{id:guid}/revisions/{revision:int}/restore", async (Guid id, int revision, TemplateService svc, HttpContext http, CancellationToken ct) =>
            await Conditional(http, rev => svc.RestoreRevisionAsync(id, revision, rev, ct), t => t.Revision).ConfigureAwait(false));

        // ── Public documentation administration (ADR-058 Phase E) ──────────────────────────────
        g.MapGet("/spaces/{key}/public-portal", async (string key, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.GetPortalAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/spaces/{key}/public-portal", async (string key, UpdatePublicPortalRequest body, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.UpdatePortalAsync(key, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/public-pages", async (string key, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.ListPagesAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/public-access", async (Guid id, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.GetPagePublicAccessAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/content/{id:guid}/public-settings", async (Guid id, UpdatePagePublicSettingsRequest body, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.UpdatePageSettingsAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/seo", async (Guid id, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.GetPageSeoAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/content/{id:guid}/seo", async (Guid id, UpdatePageSeoRequest body, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.UpdatePageSeoAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/public-portal/preview-token", async (string key, CreatePublicPreviewTokenRequest body, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.CreatePreviewTokenAsync(key, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/public-pages/bulk-publish", async (string key, PublicDocumentationAdminService svc, CancellationToken ct) =>
            (await svc.BulkPublishSpaceAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // ── Tenant-scope permissions (who may create spaces) ───────────────────────────────────
        var admin = api.MapGroup("/tenant").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);
        admin.MapGet("/path-link-rewrites", async (TenantPathLinkRewriteService svc, CancellationToken ct) =>
            (await svc.ListAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        admin.MapPost("/path-link-rewrites", async (UpsertTenantPathLinkRewriteRequest body, TenantPathLinkRewriteService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(r => Results.Created($"/api/v1/tenant/path-link-rewrites/{r.Id}", r)));
        admin.MapPut("/path-link-rewrites/{id:guid}", async (Guid id, UpsertTenantPathLinkRewriteRequest body, TenantPathLinkRewriteService svc, CancellationToken ct) =>
            (await svc.UpdateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        admin.MapDelete("/path-link-rewrites/{id:guid}", async (Guid id, TenantPathLinkRewriteService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp(_ => Results.NoContent()));
        admin.MapGet("/permissions", async (SpaceService svc, CancellationToken ct) => Results.Ok(await svc.GetTenantPermissionsAsync(ct).ConfigureAwait(false)));
        admin.MapPut("/permissions", async (ReplaceGrantsRequest body, SpaceService svc, CancellationToken ct) =>
            (await svc.ReplaceTenantPermissionsAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // Whether the caller may create spaces (drives the "Create space" button).
        g.MapGet("/spaces-capabilities", async (Raavi.Wiki.Security.WikiAuthorizer authz, CancellationToken ct) =>
            Results.Ok(new { canCreateSpaces = await authz.CanCreateSpacesAsync(ct).ConfigureAwait(false) }));
    }

    /// <summary>Runs an update that requires <c>If-Match</c> and returns the new representation with its ETag.</summary>
    private static async Task<IResult> Conditional<T>(HttpContext http, Func<int, Task<Result<T>>> operation, Func<T, int> revision)
    {
        var expected = ETags.RequireIfMatch(http.Request);
        if (!expected.IsSuccess)
        {
            return expected.Error!.ToProblem();
        }

        var result = await operation(expected.Value).ConfigureAwait(false);
        return result.ToHttp(v => ETags.OkWithETag(http, v, revision(v)));
    }
}
