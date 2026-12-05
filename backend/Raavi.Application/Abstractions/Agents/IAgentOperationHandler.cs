using System.Text.Json;
using Raavi.Application.Common;

namespace Raavi.Application.Abstractions.Agents;

/// <summary>
/// Executes preview and commit for one <see cref="OperationType"/>. Implemented by owning feature modules (Wiki, Integrations, …).
/// </summary>
public interface IAgentOperationHandler
{
    string OperationType { get; }

    /// <summary>Parse and canonicalize arguments; reject unknown or malicious shapes.</summary>
    Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken);

    /// <summary>Read-only validation and human-facing preview. Must not mutate tenant data.</summary>
    Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken);

    /// <summary>Perform the mutation after server-side approval. Called only from the agent orchestrator.</summary>
    Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken);
}