using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Integrations.Connectors;

public sealed class JiraTaskUnlinkAgentOperationHandler(TaskIssueLinkService links) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.JiraTaskUnlink;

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

        if (!raw.TryGetProperty("linkId", out var lid) || lid.ValueKind != JsonValueKind.String || !Guid.TryParse(lid.GetString(), out var linkId))
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "linkId must be a UUID."));
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { taskId = taskId.Value, linkId }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var linkId = arguments.GetProperty("linkId").GetGuid();
        var validated = await links.ValidateUnlinkForAgentAsync(taskId, linkId, cancellationToken).ConfigureAwait(false);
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
            action = "unlink",
            linkId = v.LinkId,
            connectorId = v.ConnectorId,
            connectorName = v.ConnectorName,
            issueKey = v.IssueKey,
            summary = v.Summary,
            status = v.Status,
        });
        var summary = $"Unlink Jira {v.IssueKey} from task \"{v.TaskTitle}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var linkId = arguments.GetProperty("linkId").GetGuid();
        var removed = await links.UnlinkAsync(taskId, linkId, cancellationToken).ConfigureAwait(false);
        if (!removed.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(removed.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { taskId, linkId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}