using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

internal static class WikiAgentOperationSupport
{
    internal static Result<JsonElement> RequireObject(JsonElement raw) =>
        raw.ValueKind != JsonValueKind.Object
            ? Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."))
            : Result<JsonElement>.Success(raw);

    internal static Result<Guid> ParsePageId(JsonElement raw)
    {
        if (!raw.TryGetProperty("pageId", out var idEl) || idEl.ValueKind != JsonValueKind.String || !Guid.TryParse(idEl.GetString(), out var pageId))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", "pageId must be a UUID."));
        }

        return Result<Guid>.Success(pageId);
    }

    internal static JsonElement CommentBodyFromText(string text)
    {
        var doc = RaaviDocument.FromPlainText(text.Trim());
        return JsonDocument.Parse(doc.Json).RootElement;
    }
}