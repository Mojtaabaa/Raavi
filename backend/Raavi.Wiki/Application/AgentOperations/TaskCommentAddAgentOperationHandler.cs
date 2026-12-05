using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class TaskCommentAddAgentOperationHandler(TaskService tasks, TaskCollaborationService collaboration) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.TaskCommentAdd;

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

        JsonElement body;
        string? plainText = null;
        if (raw.TryGetProperty("body", out var bodyEl))
        {
            try
            {
                _ = RaaviDocument.Parse(bodyEl);
                body = bodyEl;
            }
            catch (DomainException ex)
            {
                return Result<JsonElement>.Failure(new Error(ex.Code, ex.Message));
            }
        }
        else if (raw.TryGetProperty("text", out var textEl) && textEl.ValueKind == JsonValueKind.String)
        {
            plainText = (textEl.GetString() ?? string.Empty).Trim();
            if (plainText.Length is 0 or > 8000)
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "text must be 1–8000 characters."));
            }

            body = TaskAgentOperationSupport.CommentBodyFromText(plainText);
        }
        else
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "text or body is required."));
        }

        var loaded = await tasks.GetAsync(taskId.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<JsonElement>.Failure(loaded.Error!);
        }

        var normalized = JsonSerializer.SerializeToElement(new { taskId = taskId.Value, body, plainText });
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

        var plain = arguments.TryGetProperty("plainText", out var pt) && pt.ValueKind == JsonValueKind.String
            ? pt.GetString()
            : RaaviDocument.Parse(arguments.GetProperty("body")).PlainText;

        var preview = JsonSerializer.SerializeToElement(new
        {
            taskId,
            spaceKey = loaded.Value.SpaceKey,
            title = loaded.Value.Title,
            commentPlainText = plain,
        });

        var summary = $"Add comment on task \"{loaded.Value.Title}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var taskId = arguments.GetProperty("taskId").GetGuid();
        var body = arguments.GetProperty("body");
        var created = await collaboration.CreateCommentAsync(taskId, new TaskCommentBodyRequest(body), parentId: null, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var c = created.Value;
        var result = JsonSerializer.SerializeToElement(new { commentId = c.Id, taskId, createdAt = c.CreatedAt });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}