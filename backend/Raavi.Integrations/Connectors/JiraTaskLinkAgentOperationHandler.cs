using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Integrations.Connectors;

public sealed class JiraTaskLinkAgentOperationHandler(TaskIssueLinkService links) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.JiraTaskLink;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = JiraAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var taskId = JiraAgentOperationSupport.ParseTaskId(raw);
        var connectorId = JiraAgentOperationSupport.ParseConnectorId(raw);
        var issueKeyOrId = JiraAgentOperationSupport.ParseIssueKeyOrId(raw);
        if (!taskId.IsSuccess)
        {
            return Result<JsonElement>.Failure(taskId.Error!);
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
        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { taskId = taskId.Value, request }, AgentJiraJson.Options));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var request = JsonSerializer.Deserialize<LinkJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var validated = await links.ValidateLinkExistingForAgentAsync(taskId, request, cancellationToken).ConfigureAwait(false);
        if (!validated.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(validated.Error!);
        }

        var v = validated.Value;
        var preview = JsonSerializer.SerializeToElement(new
        {
            taskId = v.TaskId,
            spaceKey = v.SpaceKey,
            taskTitle = v.TaskTitle,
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
        var summary = $"Link Jira {v.IssueKey} to task \"{v.TaskTitle}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var request = JsonSerializer.Deserialize<LinkJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var linked = await links.LinkExistingAsync(taskId, request, cancellationToken).ConfigureAwait(false);
        if (!linked.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(linked.Error!);
        }

        var dto = linked.Value;
        var result = JsonSerializer.SerializeToElement(new { linkId = dto.Id, taskId, issueKey = dto.IssueKey, issueId = dto.IssueId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}