using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Infrastructure.Http;

namespace Raavi.AI.Handoff;

public static class HandoffEndpoints
{
    public static void MapHandoffEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("/handoff").RequireHostKind(RaaviHostKind.Tenant);
        var members = g.MapGroup(string.Empty).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        var admin = g.MapGroup("/admin").RequireAuthorization(RaaviPolicies.TenantAdministrator);

        members.MapGet("/providers", async (HandoffProviderCatalog catalog, CancellationToken ct) =>
            Results.Ok(await catalog.ListEnabledForUserAsync(ct).ConfigureAwait(false)));
        members.MapGet("/config", (HandoffProviderCatalog catalog) =>
            Results.Ok(new { maxContentLength = catalog.MaxContentLength }));

        members.MapGet("/preferences", async (AiHandoffPreferenceService svc, CancellationToken ct) =>
            (await svc.GetAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPut("/preferences", async (UpdateHandoffPreferenceRequest body, AiHandoffPreferenceService svc, CancellationToken ct) =>
            (await svc.UpdateAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        admin.MapGet("/providers", async (HandoffProviderCatalog catalog, CancellationToken ct) =>
            Results.Ok(await catalog.MergeAsync(includeDisabled: true, ct).ConfigureAwait(false)));
        admin.MapPost("/providers", async (UpsertHandoffProviderRequest body, AiHandoffAdminService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(p => Results.Created($"/api/v1/handoff/admin/providers/{p.Id:D}", p)));
        admin.MapPut("/providers/reorder", async (ReorderHandoffProvidersRequest body, AiHandoffAdminService svc, CancellationToken ct) =>
            (await svc.ReorderAsync(body, ct).ConfigureAwait(false)).ToHttp(n => Results.Ok(new { updated = n })));
        admin.MapPut("/providers/{id:guid}", async (Guid id, UpsertHandoffProviderRequest body, AiHandoffAdminService svc, CancellationToken ct) =>
            (await svc.UpdateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        admin.MapDelete("/providers/{id:guid}", async (Guid id, AiHandoffAdminService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());
    }
}