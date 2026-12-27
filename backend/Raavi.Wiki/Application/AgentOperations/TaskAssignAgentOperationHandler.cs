using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class TaskAssignAgentOperationHandler(TaskService tasks) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.TaskAssign;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = TaskAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var taskId = TaskAgentOperationSupport.ParseTaskId(raw);
        if (!taskId.IsSuccess)
        {
            return Result<JsonElement>.Failure(taskId.Error!);
        }

        IReadOnlyList<TaskAssigneeWrite>? assignees = null;
        Guid? assigneeId = null;
        if (raw.TryGetProperty("assignees", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            assignees = TaskAgentOperationSupport.ParseAssigneeWrites(arr);
            if (assignees is null)
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "assignees must be an array of { userId, role?, isPrimary? }."));
            }
        }
        else if (raw.TryGetProperty("assigneeId", out var a))
        {
            if (a.ValueKind == JsonValueKind.Null)
            {
                assigneeId = null;
            }
            else if (a.ValueKind == JsonValueKind.String && Guid.TryParse(a.GetString(), out var aid))
            {
                assigneeId = aid;
            }
            else
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "assigneeId must be a UUID or null."));
            }
        }
        else
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "assignees or assigneeId is required."));
        }

        var loaded = await tasks.GetAsync(taskId.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<JsonElement>.Failure(loaded.Error!);
        }

        if (!loaded.Value.Rights.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var current = loaded.Value;
        var mergeRequest = TaskAgentOperationSupport.BaseFromTask(current, assigneeId, assignees);

        var normalized = JsonSerializer.SerializeToElement(new
        {
            taskId = taskId.Value,
            expectedRevision = current.Revision,
            request = mergeRequest,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        var current = await tasks.GetAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!current.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(current.Error!);
        }

        if (!current.Value.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        if (current.Value.Revision != expected)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var before = await tasks.ListAssigneesAsync(taskId, includeRemoved: false, cancellationToken).ConfigureAwait(false);
        var proposed = JsonSerializer.Deserialize<TaskRequest>(arguments.GetProperty("request").GetRawText())!;
        var preview = JsonSerializer.SerializeToElement(new
        {
            taskId,
            spaceKey = current.Value.SpaceKey,
            title = current.Value.Title,
            expectedRevision = expected,
            assignees = new
            {
                before = before.IsSuccess ? TaskAgentOperationSupport.SerializeAssignees(before.Value) : JsonSerializer.SerializeToElement(Array.Empty<object>()),
                after = proposed.Assignees,
                assigneeId = new { before = current.Value.AssigneeId, after = proposed.AssigneeId },
            },
        });

        var summary = $"Assign task \"{current.Value.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        var request = JsonSerializer.Deserialize<TaskRequest>(arguments.GetProperty("request").GetRawText())!;
        var loaded = await tasks.GetAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(loaded.Error!);
        }

        var merge = TaskAgentOperationSupport.BaseFromTask(loaded.Value, request.AssigneeId, request.Assignees);

        var updated = await tasks.UpdateAsync(taskId, expected, merge, cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { taskId = updated.Value.Id, revision = updated.Value.Revision, assignees = updated.Value.Assignees });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}