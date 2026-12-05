using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Common;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class TaskCreateAgentOperationHandler(TaskService tasks, SpaceService spaces) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.TaskCreate;

    public Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = TaskAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Task.FromResult(Result<JsonElement>.Failure(obj.Error!));
        }

        if (!raw.TryGetProperty("spaceKey", out _))
        {
            return Task.FromResult(Result<JsonElement>.Failure(new Error("agent.args_invalid", "spaceKey is required.")));
        }

        var req = TaskAgentOperationSupport.BuildCreateRequest(raw);
        if (!req.IsSuccess)
        {
            return Task.FromResult(Result<JsonElement>.Failure(req.Error!));
        }

        var spaceKey = TaskAgentOperationSupport.ParseSpaceKey(raw);
        if (!spaceKey.IsSuccess)
        {
            return Task.FromResult(Result<JsonElement>.Failure(spaceKey.Error!));
        }

        var normalized = JsonSerializer.SerializeToElement(new { spaceKey = spaceKey.Value, request = req.Value });
        return Task.FromResult(Result<JsonElement>.Success(normalized));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var spaceKey = arguments.GetProperty("spaceKey").GetString()!;
        var space = await spaces.LoadAsync(spaceKey, requireView: true, cancellationToken).ConfigureAwait(false);
        if (space is null)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanWrite(PermissionAction.Edit))
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var request = JsonSerializer.Deserialize<TaskRequest>(arguments.GetProperty("request").GetRawText())!;
        var preview = JsonSerializer.SerializeToElement(new
        {
            spaceKey,
            spaceName = space.Space.Name,
            title = request.Title,
            notes = request.Notes,
            assigneeId = request.AssigneeId,
            dueDate = request.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            startDate = request.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            parentTaskId = request.ParentTaskId,
            contentId = request.ContentId,
            priority = request.Priority,
            assignees = request.Assignees,
        });

        var summary = $"Create task \"{request.Title}\" in space {spaceKey}";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var spaceKey = arguments.GetProperty("spaceKey").GetString()!;
        var request = JsonSerializer.Deserialize<TaskRequest>(arguments.GetProperty("request").GetRawText())!;
        var created = await tasks.CreateAsync(spaceKey, request, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var t = created.Value;
        var result = JsonSerializer.SerializeToElement(new { taskId = t.Id, title = t.Title, spaceKey = t.SpaceKey, revision = t.Revision });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}