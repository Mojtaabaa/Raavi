using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.AI;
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

        g.MapPost("/ai-prompts/{id:guid}/run", async (Guid id, AiPromptRunRequest body, AiPromptService svc, AiService ai, HttpContext http, CancellationToken ct) =>
        {
            var prep = await svc.PrepareRunAsync(id, body, ct).ConfigureAwait(false);
            if (!prep.IsSuccess)
            {
                return prep.Error!.ToProblem();
            }

            var begin = await ai.BeginStreamAsync("ai_prompt", prep.Value.Prompt.MaxOutputTokens, ct).ConfigureAwait(false);
            if (!begin.IsSuccess)
            {
                return begin.Error!.ToProblem();
            }

            http.Response.StatusCode = 200;
            http.Response.ContentType = "text/event-stream; charset=utf-8";
            http.Response.Headers.CacheControl = "no-cache";
            http.Response.Headers["X-Accel-Buffering"] = "no";

            var startedAt = DateTimeOffset.UtcNow;
            var outputBuilder = new System.Text.StringBuilder();
            try
            {
                await foreach (var chunk in ai.StreamAsync(begin.Value, prep.Value.Messages, ct).ConfigureAwait(false))
                {
                    outputBuilder.Append(chunk);
                    var line = $"data: {JsonSerializer.Serialize(new { text = chunk })}\n\n";
                    await http.Response.WriteAsync(line, ct).ConfigureAwait(false);
                    await http.Response.Body.FlushAsync(ct).ConfigureAwait(false);
                }

                await svc.RecordExecutionAsync(
                    id,
                    prep.Value.InputScope,
                    prep.Value.PageId,
                    prep.Value.InputLength,
                    outputBuilder.Length,
                    0, 0,
                    startedAt,
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Results.Empty;
            }
            catch (AiProviderException ex)
            {
                if (!http.Response.HasStarted)
                {
                    return Results.Problem(title: ex.Message, statusCode: 503);
                }

                await http.Response.WriteAsync($"event: error\ndata: {JsonSerializer.Serialize(new { code = ex.Code, message = ex.Message })}\n\n", CancellationToken.None).ConfigureAwait(false);
            }

            await http.Response.WriteAsync("data: [DONE]\n\n", CancellationToken.None).ConfigureAwait(false);
            await http.Response.Body.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            return Results.Empty;
        });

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

        g.MapGet("/admin/ai-prompts/{id:guid}/stats", async (Guid id, AiPromptService svc, CancellationToken ct) =>
            (await svc.AdminStatsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }
}
