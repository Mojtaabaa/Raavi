using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPagePublishAgentOperationHandler(PageService pages, PublishingService publishing) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPagePublish;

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

        string? changeSummary = null;
        if (raw.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String)
        {
            changeSummary = cs.GetString()?.Trim();
            if (changeSummary?.Length > 500)
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "changeSummary max 500 characters."));
            }
        }

        var draft = await publishing.GetDraftAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!draft.IsSuccess)
        {
            return Result<JsonElement>.Failure(draft.Error!);
        }

        var page = await pages.GetAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanPublish)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var normalized = JsonSerializer.SerializeToElement(new
        {
            pageId = pageId.Value,
            expectedDraftRevision = draft.Value.Revision,
            changeSummary,
            pageTitle = page.Value.Title,
            spaceKey = page.Value.SpaceKey,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var expectedDraftRevision = arguments.GetProperty("expectedDraftRevision").GetInt32();
        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanPublish)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var draft = await publishing.GetDraftAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!draft.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(draft.Error!);
        }

        if (draft.Value.Revision != expectedDraftRevision)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            pageTitle = page.Value.Title,
            spaceKey = page.Value.SpaceKey,
            expectedDraftRevision,
            draftRevision = draft.Value.Revision,
            changeSummary = arguments.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String ? cs.GetString() : null,
        });

        var summary = $"Publish page \"{page.Value.Title}\" ({page.Value.SpaceKey})";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var expectedDraftRevision = arguments.GetProperty("expectedDraftRevision").GetInt32();
        string? changeSummary = null;
        if (arguments.TryGetProperty("changeSummary", out var cs) && cs.ValueKind == JsonValueKind.String)
        {
            changeSummary = cs.GetString();
        }

        var published = await publishing.PublishAsync(pageId, expectedDraftRevision, new PublishRequestBody(changeSummary, null), cancellationToken).ConfigureAwait(false);
        if (!published.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(published.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new
        {
            pageId,
            outcome = published.Value.Outcome.ToString(),
            revision = published.Value.Page.Revision,
            version = published.Value.Page.Version,
            title = published.Value.Page.Title,
            spaceKey = published.Value.Page.SpaceKey,
        });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}