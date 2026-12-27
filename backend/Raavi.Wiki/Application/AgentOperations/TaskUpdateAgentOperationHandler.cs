using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class TaskUpdateAgentOperationHandler(TaskService tasks) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.TaskUpdate;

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

        var loaded = await tasks.GetAsync(taskId.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<JsonElement>.Failure(loaded.Error!);
        }

        if (!loaded.Value.Rights.CanEdit)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var merged = TaskAgentOperationSupport.MergeForUpdate(loaded.Value, raw);
        var normalized = JsonSerializer.SerializeToElement(new
        {
            taskId = taskId.Value,
            expectedRevision = loaded.Value.Revision,
            request = merged,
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

        var current = loaded.Value;
        if (!current.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        if (current.Revision != expected)
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var proposed = JsonSerializer.Deserialize<TaskRequest>(arguments.GetProperty("request").GetRawText())!;
        var preview = JsonSerializer.SerializeToElement(new
        {
            taskId,
            spaceKey = current.SpaceKey,
            expectedRevision = expected,
            title = FieldDiff(current.Title, proposed.Title),
            notes = FieldDiff(current.Notes, proposed.Notes),
            dueDate = FieldDiff(current.DueDate, proposed.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            priority = FieldDiff(current.Priority, proposed.Priority),
            assigneeId = FieldDiff(current.AssigneeId?.ToString(), proposed.AssigneeId?.ToString()),
        });

        var summary = $"Update task \"{current.Title}\" ({current.SpaceKey})";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var expected = arguments.GetProperty("expectedRevision").GetInt32();
        var request = JsonSerializer.Deserialize<TaskRequest>(arguments.GetProperty("request").GetRawText())!;
        var updated = await tasks.UpdateAsync(taskId, expected, request, cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var t = updated.Value;
        var result = JsonSerializer.SerializeToElement(new { taskId = t.Id, title = t.Title, revision = t.Revision, spaceKey = t.SpaceKey });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private static object FieldDiff<T>(T? before, T? after) => new { before, after };
}