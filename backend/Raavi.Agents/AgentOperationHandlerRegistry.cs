using Raavi.Application.Abstractions.Agents;

namespace Raavi.Agents;

public sealed class AgentOperationHandlerRegistry
{
    private readonly Dictionary<string, IAgentOperationHandler> _handlers;

    public AgentOperationHandlerRegistry(IEnumerable<IAgentOperationHandler> handlers)
    {
        _handlers = handlers.ToDictionary(h => h.OperationType, StringComparer.Ordinal);
    }

    public IAgentOperationHandler Require(string operationType)
    {
        if (!_handlers.TryGetValue(operationType, out var handler))
        {
            throw new InvalidOperationException($"No agent operation handler registered for '{operationType}'.");
        }

        return handler;
    }

    public bool TryGet(string operationType, out IAgentOperationHandler? handler) => _handlers.TryGetValue(operationType, out handler);
}