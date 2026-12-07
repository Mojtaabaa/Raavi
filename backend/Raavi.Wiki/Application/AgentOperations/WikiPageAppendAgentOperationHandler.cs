using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageAppendAgentOperationHandler(PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageAppend;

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

        if (!raw.TryGetProperty("text", out var textEl) || textEl.ValueKind != JsonValueKind.String)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "text is required."));
        }

        var text = (textEl.GetString() ?? string.Empty).Trim();
        if (text.Length is 0 or > 8000)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "text must be 1–8000 characters."));
        }

        string? changeSummary = null;
        if (raw.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String)
        {
            changeSummary = cs.GetString()?.Trim();
            if (changeSummary?.Length > 500)
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "changeSummary max 500 characters."));
            }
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

        var currentBody = page.Value.Body ?? JsonDocument.Parse(RaaviDocument.Empty.Json).RootElement;
        RaaviDocument merged;
        try
        {
            merged = RaaviDocument.AppendPlainText(RaaviDocument.Parse(currentBody), text);
        }
        catch (DomainException ex)
        {
            return Result<JsonElement>.Failure(new Error(ex.Code, ex.Message));
        }

        var bodyJson = JsonDocument.Parse(merged.Json).RootElement;
        var normalized = JsonSerializer.SerializeToElement(new
        {
            pageId = pageId.Value,
            expectedRevision = page.Value.Revision,
            title = page.Value.Title,
            body = bodyJson,
            appendedPlainText = text,
            changeSummary,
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

        if (!page.Value.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        if (page.Value.Revision != expectedRevision)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var proposedBody = arguments.GetProperty("body");
        RaaviDocument proposedDoc;
        try
        {
            proposedDoc = RaaviDocument.Parse(proposedBody);
        }
        catch (DomainException ex)
        {
            return Result<AgentOperationPreview>.Failure(new Error(ex.Code, ex.Message));
        }

        var currentBody = page.Value.Body ?? JsonDocument.Parse(RaaviDocument.Empty.Json).RootElement;
        var currentDoc = RaaviDocument.Parse(currentBody);
        var appended = arguments.GetProperty("appendedPlainText").GetString();

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            spaceKey = page.Value.SpaceKey,
            pageTitle = page.Value.Title,
            expectedRevision,
            appendedPlainText = appended,
            bodyPlainText = new
            {
                before = Truncate(currentDoc.PlainText, 1500),
                after = Truncate(proposedDoc.PlainText, 1500),
            },
            changeSummary = arguments.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String ? cs.GetString() : null,
        });

        var summary = $"Append to page \"{page.Value.Title}\" ({page.Value.SpaceKey})";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var expectedRevision = arguments.GetProperty("expectedRevision").GetInt32();
        var title = arguments.GetProperty("title").GetString()!;
        var body = arguments.GetProperty("body");
        string? changeSummary = null;
        if (arguments.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String)
        {
            changeSummary = cs.GetString();
        }

        var request = new UpdatePageRequest(title, body, changeSummary);
        var updated = await pages.UpdateAsync(pageId, expectedRevision, request, cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new
        {
            pageId = updated.Value.Id,
            title = updated.Value.Title,
            revision = updated.Value.Revision,
            version = updated.Value.Version,
            spaceKey = updated.Value.SpaceKey,
        });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private static string? Truncate(string? text, int max) =>
        text is null ? null : text.Length <= max ? text : text[..max] + "…";
}