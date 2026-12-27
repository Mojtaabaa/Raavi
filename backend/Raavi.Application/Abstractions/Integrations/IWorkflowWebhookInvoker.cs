namespace Raavi.Application.Abstractions.Integrations;

/// <summary>Delivers a workflow-selected outbound webhook (ADR-031 extension). Implemented in the Integrations module.</summary>
public interface IWorkflowWebhookInvoker
{
    /// <summary>Returns a short note for the workflow run log (success or reason skipped).</summary>
    Task<string> InvokeAsync(Guid webhookId, Guid spaceId, string triggerEventType, Guid correlationEventId, IReadOnlyDictionary<string, object> data, CancellationToken cancellationToken = default);
}