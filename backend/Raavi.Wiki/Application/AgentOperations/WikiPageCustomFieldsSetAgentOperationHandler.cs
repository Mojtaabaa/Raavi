using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageCustomFieldsSetAgentOperationHandler(PageService pages, PageCustomFieldService customFields) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageCustomFieldsSet;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = WikiAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var pageId = WikiAgentOperationSupport.ParsePageId(raw);
        if (!pageId.IsSuccess)
        {
            return Result<JsonElement>.Failure(pageId.Error!);
        }

        if (!raw.TryGetProperty("values", out var valuesEl) || valuesEl.ValueKind != JsonValueKind.Object)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "values must be an object."));
        }

        var page = await pages.GetAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var current = await customFields.GetValuesAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!current.IsSuccess)
        {
            return Result<JsonElement>.Failure(current.Error!);
        }

        if (!current.Value.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var valuesDict = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in valuesEl.EnumerateObject())
        {
            valuesDict[prop.Name] = prop.Value.Clone();
        }

        var normalized = JsonSerializer.SerializeToElement(new
        {
            pageId = pageId.Value,
            expectedRevision = current.Value.Revision,
            values = valuesDict,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var expectedRevision = arguments.GetProperty("expectedRevision").GetInt32();
        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(page.Error!);
        }

        var current = await customFields.GetValuesAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!current.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(current.Error!);
        }

        if (current.Value.Revision != expectedRevision)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var proposed = arguments.GetProperty("values");
        var changes = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var prop in proposed.EnumerateObject())
        {
            var key = prop.Name;
            current.Value.Values.TryGetValue(key, out var before);
            var beforeJson = before.ValueKind == JsonValueKind.Undefined ? null : before.ToString();
            var afterJson = prop.Value.ToString();
            if (!string.Equals(beforeJson, afterJson, StringComparison.Ordinal))
            {
                changes[key] = new { before = beforeJson, after = afterJson };
            }
        }

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            pageTitle = page.Value.Title,
            spaceKey = page.Value.SpaceKey,
            expectedRevision,
            changes,
        });

        var summary = changes.Count > 0
            ? $"Set {changes.Count} page field(s) on \"{page.Value.Title}\""
            : $"Update page fields on \"{page.Value.Title}\" (no value changes)";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var expectedRevision = arguments.GetProperty("expectedRevision").GetInt32();
        var valuesDict = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in arguments.GetProperty("values").EnumerateObject())
        {
            valuesDict[prop.Name] = prop.Value.Clone();
        }

        var updated = await customFields.UpdateValuesAsync(pageId, expectedRevision, new ContentCustomFieldsRequest(valuesDict), cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { pageId, revision = updated.Value.Revision });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}