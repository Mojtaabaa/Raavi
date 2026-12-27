using System.Text.Json;
using System.Text.Json.Nodes;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageUpdateAgentOperationHandler(PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageUpdate;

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

        if (!raw.TryGetProperty("title", out var titleEl) || titleEl.ValueKind != JsonValueKind.String)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "title is required."));
        }

        var title = ContentNode.NormalizeTitle(titleEl.GetString() ?? string.Empty);
        if (title.Length is 0 or > 500)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "title must be 1–500 characters."));
        }

        if (!raw.TryGetProperty("body", out var bodyEl))
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "body is required."));
        }

        RaaviDocument bodyDoc;
        try
        {
            bodyDoc = RaaviDocument.Parse(bodyEl);
        }
        catch (DomainException ex)
        {
            return Result<JsonElement>.Failure(new Error(ex.Code, ex.Message));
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

        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var bodyJson = JsonDocument.Parse(bodyDoc.Json).RootElement;
        var normalized = JsonSerializer.SerializeToElement(new
        {
            pageId,
            expectedRevision = page.Value.Revision,
            title,
            body = bodyJson,
            changeSummary,
        });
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

        var expectedRevision = arguments.GetProperty("expectedRevision").GetInt32();
        if (page.Value.Revision != expectedRevision)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var proposedTitle = arguments.GetProperty("title").GetString()!;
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
        var diffBlocks = DocumentDiff.Compare(currentDoc.Doc, proposedDoc.Doc);
        var diffSummary = BuildDiffSummary(diffBlocks, page.Value.Title, proposedTitle);

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            spaceKey = page.Value.SpaceKey,
            expectedRevision,
            title = new { before = page.Value.Title, after = proposedTitle },
            bodyPlainText = new { before = Truncate(currentDoc.PlainText, 2000), after = Truncate(proposedDoc.PlainText, 2000) },
            changeSummary = arguments.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String ? cs.GetString() : null,
            contentChanges = diffBlocks
                .Where(b => b.Op != DiffOp.Equal)
                .Take(20)
                .Select(b => new { op = b.Op.ToString(), type = b.Type, before = Truncate(b.Before, 400), after = Truncate(b.After, 400) })
                .ToList(),
        });

        var summary = $"Update page \"{page.Value.Title}\" ({page.Value.SpaceKey}) — {diffSummary}";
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

    private static string BuildDiffSummary(IReadOnlyList<DiffBlock> blocks, string beforeTitle, string afterTitle)
    {
        var parts = new List<string>();
        if (!string.Equals(beforeTitle, afterTitle, StringComparison.Ordinal))
        {
            parts.Add("title");
        }

        if (blocks.Any(b => b.Op != DiffOp.Equal))
        {
            parts.Add("body");
        }

        return parts.Count == 0 ? "no visible changes" : string.Join(" + ", parts);
    }

    private static string? Truncate(string? text, int max) =>
        text is null ? null : text.Length <= max ? text : text[..max] + "…";
}