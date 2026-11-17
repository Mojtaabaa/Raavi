using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Api;

/// <summary>Admin-managed AI prompt templates. Tenant host only.</summary>
public static class AiPromptEndpoints
{
    public static void MapAiPromptEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);

        // ── User-facing ───────────────────────────────────────────────────
        g.MapGet("/ai-prompts", async (AiPromptService svc, CancellationToken ct) =>
            (await svc.ListEnabledAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // ── Admin CRUD ────────────────────────────────────────────────────
        g.MapGet("/admin/ai-prompts", async (string? q, bool? enabled, string? category, int? skip, int? take, AiPromptService svc, CancellationToken ct) =>
            (await svc.AdminListAsync(q, enabled, category, skip ?? 0, take ?? 100, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/admin/ai-prompts/{id:guid}", async (Guid id, AiPromptService svc, HttpContext http, CancellationToken ct) =>
            (await svc.AdminGetAsync(id, ct).ConfigureAwait(false)).ToHttp(p => ETags.OkWithETag(http, p, p.Revision)));

        g.MapPost("/admin/ai-prompts", async (AiPromptWriteRequest body, AiPromptService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(p =>
            {
                ETags.Set(http.Response, p.Revision);
                return Results.Created($"/api/v1/admin/ai-prompts/{p.Id}", p);
            }));

        g.MapPut("/admin/ai-prompts/{id:guid}", async (Guid id, AiPromptWriteRequest body, AiPromptService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(p => ETags.OkWithETag(http, p, p.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapPost("/admin/ai-prompts/{id:guid}/enable", async (Guid id, AiPromptService svc, CancellationToken ct) =>
            (await svc.SetEnabledAsync(id, true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/admin/ai-prompts/{id:guid}/disable", async (Guid id, AiPromptService svc, CancellationToken ct) =>
            (await svc.SetEnabledAsync(id, false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/admin/ai-prompts/{id:guid}", async (Guid id, AiPromptService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());
    }
}
