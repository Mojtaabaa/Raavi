using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class TaskTransitionAgentOperationHandler(TaskService tasks, TaskTransitionService transitions) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.TaskTransition;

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

        string? transitionKey = raw.TryGetProperty("transitionKey", out var tk) && tk.ValueKind == JsonValueKind.String ? tk.GetString() : null;
        Guid? toStatusId = null;
        if (raw.TryGetProperty("toStatusId", out var ts) && ts.ValueKind == JsonValueKind.String && Guid.TryParse(ts.GetString(), out var sid))
        {
            toStatusId = sid;
        }

        if (string.IsNullOrWhiteSpace(transitionKey) && toStatusId is null)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "transitionKey or toStatusId is required."));
        }

        var loaded = await tasks.GetAsync(taskId.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<JsonElement>.Failure(loaded.Error!);
        }

        if (!loaded.Value.Rights.CanEdit && !loaded.Value.Rights.CanComplete)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var normalized = JsonSerializer.SerializeToElement(new
        {
            taskId = taskId.Value,
            expectedRevision = loaded.Value.Revision,
            transitionKey,
            toStatusId,
            fromStatus = loaded.Value.WorkflowStatus?.Name ?? loaded.Value.Status,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        var loaded = await tasks.GetAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(loaded.Error!);
        }

        if (loaded.Value.Revision != expected)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var allowed = await transitions.ListAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!allowed.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(allowed.Error!);
        }

        var transitionKey = arguments.TryGetProperty("transitionKey", out var tk) && tk.ValueKind == JsonValueKind.String ? tk.GetString() : null;
        Guid? toStatusId = arguments.TryGetProperty("toStatusId", out var ts) && ts.ValueKind == JsonValueKind.String ? ts.GetGuid() : null;
        var match = allowed.Value.Allowed.FirstOrDefault(t =>
            (toStatusId is not null && t.ToStatusId == toStatusId)
            || (!string.IsNullOrWhiteSpace(transitionKey) && string.Equals(t.Key, transitionKey, StringComparison.OrdinalIgnoreCase)));
        if (match is null)
        {
            return Result<AgentOperationPreview>.Failure(TaskTransitionService.TransitionUnknown);
        }

        var preview = JsonSerializer.SerializeToElement(new
        {
            taskId,
            spaceKey = loaded.Value.SpaceKey,
            title = loaded.Value.Title,
            expectedRevision = expected,
            fromStatus = loaded.Value.WorkflowStatus?.Name ?? loaded.Value.Status,
            toStatus = match.Name,
            transitionKey = match.Key,
            toStatusId = match.ToStatusId,
        });

        var summary = $"Change status of \"{loaded.Value.Title}\": {preview.GetProperty("fromStatus").GetString()} → {match.Name}";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        string? transitionKey = arguments.TryGetProperty("transitionKey", out var tk) && tk.ValueKind == JsonValueKind.String ? tk.GetString() : null;
        Guid? toStatusId = arguments.TryGetProperty("toStatusId", out var ts) && ts.ValueKind == JsonValueKind.String ? ts.GetGuid() : null;
        var body = new TaskTransitionRequest(transitionKey, toStatusId);
        var result = await tasks.TransitionAsync(taskId, expected, body, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(result.Error!);
        }

        var refreshed = await tasks.GetAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!refreshed.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(refreshed.Error!);
        }

        var payload = JsonSerializer.SerializeToElement(new
        {
            taskId,
            revision = refreshed.Value.Revision,
            status = refreshed.Value.WorkflowStatus?.Name ?? refreshed.Value.Status,
        });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(payload));
    }
}