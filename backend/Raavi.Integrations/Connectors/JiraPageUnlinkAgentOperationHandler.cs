using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Integrations.Connectors;

public sealed class JiraPageUnlinkAgentOperationHandler(PageIssueLinkService links) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.JiraPageUnlink;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = JiraAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var pageId = JiraAgentOperationSupport.ParsePageId(raw);
        if (!pageId.IsSuccess)
        {
            return Result<JsonElement>.Failure(pageId.Error!);
        }

        if (!raw.TryGetProperty("linkId", out var lid) || lid.ValueKind != JsonValueKind.String || !Guid.TryParse(lid.GetString(), out var linkId))
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "linkId must be a UUID."));
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { pageId = pageId.Value, linkId }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var linkId = arguments.GetProperty("linkId").GetGuid();
        var validated = await links.ValidateUnlinkForAgentAsync(pageId, linkId, cancellationToken).ConfigureAwait(false);
        if (!validated.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(validated.Error!);
        }

        var v = validated.Value;
        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId = v.PageId,
            spaceKey = v.SpaceKey,
            pageTitle = v.PageTitle,
            action = "unlink",
            linkId = v.LinkId,
            connectorId = v.ConnectorId,
            connectorName = v.ConnectorName,
            issueKey = v.IssueKey,
            summary = v.Summary,
            status = v.Status,
        });
        var summary = $"Unlink Jira {v.IssueKey} from page \"{v.PageTitle}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var linkId = arguments.GetProperty("linkId").GetGuid();
        var removed = await links.UnlinkAsync(pageId, linkId, cancellationToken).ConfigureAwait(false);
        if (!removed.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(removed.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { pageId, linkId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}