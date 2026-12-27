using System.Text.Json;
using Raavi.Application.Common;
using Raavi.Domain.Common;

namespace Raavi.Integrations.Connectors;

internal static class JiraAgentOperationSupport
{
    public static Result<JsonElement> RequireObject(JsonElement raw) =>
        raw.ValueKind == JsonValueKind.Object
            ? Result<JsonElement>.Success(raw)
            : Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."));

    public static Result<Guid> ParsePageId(JsonElement raw, string name = "pageId")
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String || !Guid.TryParse(el.GetString(), out var id))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", $"{name} must be a UUID."));
        }

        return Result<Guid>.Success(id);
    }

    public static Result<Guid> ParseTaskId(JsonElement raw, string name = "taskId")
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String || !Guid.TryParse(el.GetString(), out var id))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", $"{name} must be a UUID."));
        }

        return Result<Guid>.Success(id);
    }

    public static Result<Guid> ParseConnectorId(JsonElement raw)
    {
        if (!raw.TryGetProperty("connectorId", out var el) || el.ValueKind != JsonValueKind.String || !Guid.TryParse(el.GetString(), out var id))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", "connectorId must be a UUID."));
        }

        return Result<Guid>.Success(id);
    }

    public static Result<string> ParseIssueKeyOrId(JsonElement raw)
    {
        if (!raw.TryGetProperty("issueKeyOrId", out var el) || el.ValueKind != JsonValueKind.String)
        {
            return Result<string>.Failure(new Error("agent.args_invalid", "issueKeyOrId is required."));
        }

        var key = (el.GetString() ?? string.Empty).Trim();
        return key.Length is 0 or > 64
            ? Result<string>.Failure(new Error("agent.args_invalid", "issueKeyOrId must be 1–64 characters."))
            : Result<string>.Success(key);
    }

    public static TextQuoteDto? ParseQuote(JsonElement raw)
    {
        if (!raw.TryGetProperty("quote", out var q) || q.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? Exact = q.TryGetProperty("exact", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
        string? Prefix = q.TryGetProperty("prefix", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
        string? Suffix = q.TryGetProperty("suffix", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
        string? AnchorJson = q.TryGetProperty("anchorJson", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() : null;
        return new TextQuoteDto(Exact, Prefix, Suffix, AnchorJson);
    }

    public static Result<CreateJiraIssueRequest> BuildCreateRequest(JsonElement raw)
    {
        var connector = ParseConnectorId(raw);
        if (!connector.IsSuccess)
        {
            return Result<CreateJiraIssueRequest>.Failure(connector.Error!);
        }

        if (!raw.TryGetProperty("projectKey", out var pk) || pk.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(pk.GetString()))
        {
            return Result<CreateJiraIssueRequest>.Failure(new Error("agent.args_invalid", "projectKey is required."));
        }

        if (!raw.TryGetProperty("issueTypeId", out var it) || it.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(it.GetString()))
        {
            return Result<CreateJiraIssueRequest>.Failure(new Error("agent.args_invalid", "issueTypeId is required."));
        }

        string? summary = raw.TryGetProperty("summary", out var sm) && sm.ValueKind == JsonValueKind.String ? sm.GetString()?.Trim() : null;
        string? description = raw.TryGetProperty("description", out var desc) && desc.ValueKind == JsonValueKind.String ? desc.GetString() : null;
        bool? append = null;
        if (raw.TryGetProperty("appendSourceTemplate", out var ap) && ap.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            append = ap.GetBoolean();
        }

        return Result<CreateJiraIssueRequest>.Success(new CreateJiraIssueRequest(
            connector.Value,
            pk.GetString()!,
            it.GetString()!,
            summary,
            description,
            append,
            null,
            ParseQuote(raw)));
    }
}