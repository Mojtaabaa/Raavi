using Raavi.Application.Abstractions.Agents;

namespace Raavi.Agents.Application;

internal sealed class NoOpAgentOperationNotifier : IAgentOperationNotifier
{
    public Task NotifyLifecycleAsync(AgentOperationNotificationRequest request, CancellationToken cancellationToken) => Task.CompletedTask;
}