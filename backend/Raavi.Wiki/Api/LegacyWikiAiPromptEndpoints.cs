using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Infrastructure.Http;
using Raavi.Application.Abstractions.Wiki;

namespace Raavi.Wiki.Api;

public sealed record LegacyWikiAiPromptMigrateRequest(bool IncludeDisabled);

/// <summary>Admin-only migration from legacy <c>content.AiPrompts</c> into Prompt Hub.</summary>
public static class LegacyWikiAiPromptEndpoints
{
    public static void MapLegacyWikiAiPromptEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var admin = api.MapGroup("").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);
        admin.MapGet("/admin/legacy-wiki-ai-prompts/status", async (ILegacyWikiAiPromptMigration svc, CancellationToken ct) =>
            (await svc.StatusAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        admin.MapPost("/admin/legacy-wiki-ai-prompts/migrate", async (LegacyWikiAiPromptMigrateRequest? body, ILegacyWikiAiPromptMigration svc, CancellationToken ct) =>
            (await svc.MigrateAsync(body?.IncludeDisabled ?? false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }
}