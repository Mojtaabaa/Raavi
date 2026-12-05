using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class TaskTimeLogAgentOperationHandler(TaskService tasks, TaskTimeService time) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.TaskTimeLog;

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

        if (!raw.TryGetProperty("durationMinutes", out var dm) || !dm.TryGetInt32(out var duration) || duration <= 0)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "durationMinutes must be a positive integer."));
        }

        var workDate = TaskAgentOperationSupport.ParseDate(raw, "workDate");
        string? description = raw.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString()?.Trim() : null;
        if (description?.Length > 500)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "description max 500 characters."));
        }

        var userId = TaskAgentOperationSupport.ParseOptionalUuid(raw, "userId");
        var loaded = await tasks.GetAsync(taskId.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<JsonElement>.Failure(loaded.Error!);
        }

        var write = new TaskTimeWrite(userId, workDate, duration, description);
        var fingerprint = JsonSerializer.Serialize(write);
        var normalized = JsonSerializer.SerializeToElement(new
        {
            taskId = taskId.Value,
            expectedRevision = loaded.Value.Revision,
            timeEntry = write,
            fingerprint,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var loaded = await tasks.GetAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(loaded.Error!);
        }

        var write = JsonSerializer.Deserialize<TaskTimeWrite>(arguments.GetProperty("timeEntry").GetRawText())!;
        var preview = JsonSerializer.SerializeToElement(new
        {
            taskId,
            spaceKey = loaded.Value.SpaceKey,
            title = loaded.Value.Title,
            durationMinutes = write.DurationMinutes,
            workDate = write.WorkDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            description = write.Description,
            userId = write.UserId,
        });

        var summary = $"Log {write.DurationMinutes}m on task \"{loaded.Value.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var write = JsonSerializer.Deserialize<TaskTimeWrite>(arguments.GetProperty("timeEntry").GetRawText())!;
        var created = await time.CreateAsync(taskId, write, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var e = created.Value;
        var result = JsonSerializer.SerializeToElement(new { entryId = e.Id, taskId, durationMinutes = e.DurationMinutes, workDate = e.WorkDate });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}