namespace Raavi.Wiki.Application.AgentOperations;

public static class AgentNotificationKinds
{
    public const string Pending = "agent.pending";
    public const string Approved = "agent.approved";
    public const string Rejected = "agent.rejected";
    public const string Expired = "agent.expired";
    public const string Committed = "agent.committed";
    public const string Failed = "agent.failed";
    public const string Cancelled = "agent.cancelled";

    public static string ForPhase(string phase) => phase switch
    {
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.PendingApproval => Pending,
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.Approved => Approved,
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.Rejected => Rejected,
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.Expired => Expired,
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.Committed => Committed,
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.Failed => Failed,
        Raavi.Application.Abstractions.Agents.AgentOperationNotificationPhases.Cancelled => Cancelled,
        _ => Pending,
    };
}