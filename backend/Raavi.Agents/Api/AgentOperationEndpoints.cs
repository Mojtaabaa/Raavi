using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Agents.Application;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Infrastructure.Http;

namespace Raavi.Agents.Api;

public static class AgentOperationEndpoints
{
    public static void MapAgentOperationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("agent-operations").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);

        g.MapPost("/prepare", async (PrepareAgentOperationRequest body, AgentOperationService svc, CancellationToken ct) =>
            (await svc.PrepareAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/", async (string? status, int? skip, int? take, AgentOperationService svc, CancellationToken ct) =>
            (await svc.ListMineAsync(status, skip ?? 0, take ?? 50, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/{id:guid}", async (Guid id, AgentOperationService svc, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/{id:guid}/approve", async (Guid id, ApproveAgentOperationRequest body, AgentOperationService svc, CancellationToken ct) =>
            (await svc.ApproveAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/{id:guid}/reject", async (Guid id, RejectAgentOperationRequest body, AgentOperationService svc, CancellationToken ct) =>
            (await svc.RejectAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/{id:guid}/cancel", async (Guid id, AgentOperationService svc, CancellationToken ct) =>
            (await svc.CancelAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/{id:guid}/commit", async (Guid id, AgentOperationService svc, CancellationToken ct) =>
            (await svc.CommitAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }

    public static void MapAgentAdminEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("/admin/agent-operations").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("/summary", async (int? days, AgentOperationService svc, CancellationToken ct) =>
            (await svc.AnalyticsAsync(days ?? 30, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }

    public static void MapMcpAdminEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("/admin/mcp").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("/gateway-status", async (McpGatewayStatusService svc, CancellationToken ct) =>
            Results.Ok(await svc.ProbeAsync(ct).ConfigureAwait(false)));
    }
}