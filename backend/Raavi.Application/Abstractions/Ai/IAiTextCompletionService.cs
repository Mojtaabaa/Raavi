using Raavi.Application.Common;

namespace Raavi.Application.Abstractions.Ai;

public sealed record AiChatMessage(string Role, string Content);

public sealed record AiTextCompletion(string Text, string Model, int PromptTokens, int CompletionTokens);

/// <summary>Feature modules call this instead of referencing <c>Raavi.AI</c>.</summary>
public interface IAiTextCompletionService
{
    Task<Result<AiTextCompletion>> CompleteAsync(string feature, IReadOnlyList<AiChatMessage> messages, CancellationToken ct);
}