using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Integrations.Persistence;

namespace Raavi.Integrations.Webhooks;

/// <summary>Calls one tenant webhook from a space workflow rule (by id, not by event subscription).</summary>
public sealed class WorkflowWebhookInvoker(
    IntegrationsDbContext db,
    WebhookSender sender,
    IDataProtectionProvider protection,
    ITenantContext tenant,
    IClock clock) : IWorkflowWebhookInvoker
{
    public const string WorkflowEventType = "workflow.invoked";

    public async Task<string> InvokeAsync(Guid webhookId, Guid spaceId, string triggerEventType, Guid correlationEventId, IReadOnlyDictionary<string, object> data, CancellationToken cancellationToken = default)
    {
        var w = await db.Webhooks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == webhookId, cancellationToken).ConfigureAwait(false);
        if (w is null)
        {
            return "webhook not found";
        }

        if (!w.Enabled)
        {
            return "webhook disabled";
        }

        if (w.SpaceId is { } scoped && scoped != spaceId)
        {
            return "webhook wrong space";
        }

        var payload = new Dictionary<string, object>(data) { ["trigger"] = triggerEventType };
        var body = WebhookPayload.Build(correlationEventId, WorkflowEventType, clock.UtcNow, tenant.Tenant.Slug, payload);
        string? secret;
        try
        {
            secret = protection.CreateProtector(WebhookService.ProtectorPurpose(tenant.Tenant.TenantId)).Unprotect(w.ProtectedSecret);
        }
        catch
        {
            return "webhook secret unreadable";
        }

        if (secret is null)
        {
            return "webhook secret unreadable";
        }

        var result = await sender.SendAsync(w.Url, secret, WorkflowEventType, correlationEventId, body, cancellationToken).ConfigureAwait(false);
        return result.Success ? $"webhook delivered ({result.HttpStatus})" : $"webhook failed: {result.Error}";
    }
}