using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Integrations.Connectors;

public sealed class JiraTaskIssueCreateAgentOperationHandler(TaskIssueLinkService links) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.JiraTaskIssueCreate;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = JiraAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var taskId = JiraAgentOperationSupport.ParseTaskId(raw);
        if (!taskId.IsSuccess)
        {
            return Result<JsonElement>.Failure(taskId.Error!);
        }

        var request = JiraAgentOperationSupport.BuildCreateRequest(raw);
        if (!request.IsSuccess)
        {
            return Result<JsonElement>.Failure(request.Error!);
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { taskId = taskId.Value, request = request.Value }, AgentJiraJson.Options));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var request = JsonSerializer.Deserialize<CreateJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var validated = await links.ValidateCreateIssueForAgentAsync(taskId, request, cancellationToken).ConfigureAwait(false);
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
            action = "create",
            connectorId = v.ConnectorId,
            connectorName = v.ConnectorName,
            projectKey = v.ProjectKey,
            issueTypeId = v.IssueTypeId,
            summary = v.Summary,
            description = v.Description,
            appendSourceTemplate = v.AppendSourceTemplate,
        });
        var summary = $"Create Jira issue \"{v.Summary}\" on project {v.ProjectKey} and link to task \"{v.TaskTitle}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var request = JsonSerializer.Deserialize<CreateJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var created = await links.CreateIssueAsync(taskId, request, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var dto = created.Value;
        var result = JsonSerializer.SerializeToElement(new { linkId = dto.Id, taskId, issueKey = dto.IssueKey, issueId = dto.IssueId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}