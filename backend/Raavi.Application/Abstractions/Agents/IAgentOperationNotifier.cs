using System.Text.Json;

namespace Raavi.Application.Abstractions.Agents;

/// <summary>Lifecycle notifications for agent operations (implemented by Wiki; must not fail the operation).</summary>
public interface IAgentOperationNotifier
{
    Task NotifyLifecycleAsync(AgentOperationNotificationRequest request, CancellationToken cancellationToken);
}

public static class AgentOperationNotificationPhases
{
    public const string PendingApproval = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
    public const string Expired = "expired";
    public const string Committed = "committed";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";
}

public sealed record AgentOperationNotificationRequest(
    Guid OperationId,
    Guid RequestedByUserId,
    Guid ActorUserId,
    string Phase,
    string OperationType,
    string Status,
    string Summary,
    JsonElement Preview,
    string? ErrorCode);