using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Integrations.Connectors;

public sealed class JiraPageLinkAgentOperationHandler(PageIssueLinkService links) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.JiraPageLink;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = JiraAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var pageId = JiraAgentOperationSupport.ParsePageId(raw);
        var connectorId = JiraAgentOperationSupport.ParseConnectorId(raw);
        var issueKeyOrId = JiraAgentOperationSupport.ParseIssueKeyOrId(raw);
        if (!pageId.IsSuccess)
        {
            return Result<JsonElement>.Failure(pageId.Error!);
        }

        if (!connectorId.IsSuccess)
        {
            return Result<JsonElement>.Failure(connectorId.Error!);
        }

        if (!issueKeyOrId.IsSuccess)
        {
            return Result<JsonElement>.Failure(issueKeyOrId.Error!);
        }

        var request = new LinkJiraIssueRequest(connectorId.Value, issueKeyOrId.Value, JiraAgentOperationSupport.ParseQuote(raw));
        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { pageId = pageId.Value, request }, AgentJiraJson.Options));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var request = JsonSerializer.Deserialize<LinkJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var validated = await links.ValidateLinkExistingForAgentAsync(pageId, request, cancellationToken).ConfigureAwait(false);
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
            action = "link",
            connectorId = v.ConnectorId,
            connectorName = v.ConnectorName,
            issueKey = v.IssueKey,
            issueId = v.IssueId,
            summary = v.Summary,
            status = v.Status,
            issueType = v.IssueType,
            projectKey = v.ProjectKey,
        });
        var summary = $"Link Jira {v.IssueKey} to page \"{v.PageTitle}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var request = JsonSerializer.Deserialize<LinkJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var linked = await links.LinkExistingAsync(pageId, request, cancellationToken).ConfigureAwait(false);
        if (!linked.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(linked.Error!);
        }

        var dto = linked.Value;
        var result = JsonSerializer.SerializeToElement(new { linkId = dto.Id, pageId, issueKey = dto.IssueKey, issueId = dto.IssueId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}