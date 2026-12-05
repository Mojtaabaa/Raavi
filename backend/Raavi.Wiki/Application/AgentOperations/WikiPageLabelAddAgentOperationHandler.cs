using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageLabelAddAgentOperationHandler(PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageLabelAdd;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        if (raw.ValueKind != JsonValueKind.Object)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."));
        }

        if (!raw.TryGetProperty("pageId", out var idEl) || idEl.ValueKind != JsonValueKind.String || !Guid.TryParse(idEl.GetString(), out var pageId))
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "pageId must be a UUID."));
        }

        if (!raw.TryGetProperty("label", out var labelEl) || labelEl.ValueKind != JsonValueKind.String)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "label is required."));
        }

        var label = Label.Normalize(labelEl.GetString() ?? string.Empty);
        if (label.Length is 0 or > 100)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "label must be 1–100 characters."));
        }

        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var normalized = JsonSerializer.SerializeToElement(new { pageId, label, currentLabels = page.Value.Labels });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var label = arguments.GetProperty("label").GetString()!;
        var already = page.Value.Labels.Contains(label, StringComparer.OrdinalIgnoreCase);
        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            spaceKey = page.Value.SpaceKey,
            title = page.Value.Title,
            label,
            alreadyPresent = already,
            currentLabels = page.Value.Labels,
        });

        var summary = already
            ? $"No-op: label \"{label}\" already on \"{page.Value.Title}\""
            : $"Add label \"{label}\" to \"{page.Value.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var label = arguments.GetProperty("label").GetString()!;
        var updated = await pages.AddLabelAsync(pageId, label, cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { pageId, labels = updated.Value });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}