using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageCommentAddAgentOperationHandler(PageService pages, CommentService comments) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageCommentAdd;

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

        JsonElement body;
        string? plainText = null;
        if (raw.TryGetProperty("body", out var bodyEl))
        {
            try
            {
                _ = RaaviDocument.Parse(bodyEl);
                body = bodyEl;
            }
            catch (DomainException ex)
            {
                return Result<JsonElement>.Failure(new Error(ex.Code, ex.Message));
            }
        }
        else if (raw.TryGetProperty("text", out var textEl) && textEl.ValueKind == JsonValueKind.String)
        {
            plainText = (textEl.GetString() ?? string.Empty).Trim();
            if (plainText.Length is 0 or > 8000)
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "text must be 1–8000 characters."));
            }

            body = WikiAgentOperationSupport.CommentBodyFromText(plainText);
        }
        else
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "text or body is required."));
        }

        var page = await pages.GetAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        var normalized = JsonSerializer.SerializeToElement(new { pageId = pageId.Value, body, plainText });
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

        var plain = arguments.TryGetProperty("plainText", out var pt) && pt.ValueKind == JsonValueKind.String
            ? pt.GetString()
            : RaaviDocument.Parse(arguments.GetProperty("body")).PlainText;

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            pageTitle = page.Value.Title,
            spaceKey = page.Value.SpaceKey,
            commentPlainText = plain,
        });

        var summary = $"Add comment on page \"{page.Value.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var body = arguments.GetProperty("body");
        var created = await comments.CreateAsync(pageId, new CreateCommentRequest(body, Kind: null, Anchor: null), cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var thread = created.Value;
        var createdAt = thread.Comments.Count > 0 ? thread.Comments[0].CreatedAt : (DateTimeOffset?)null;
        var result = JsonSerializer.SerializeToElement(new { threadId = thread.Id, pageId, createdAt });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}