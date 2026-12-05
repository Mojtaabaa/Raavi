using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageMoveAgentOperationHandler(PageService pages, SpaceService spaces, WikiDbContext db) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageMove;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        if (raw.ValueKind != JsonValueKind.Object)
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."));
        }

        if (!raw.TryGetProperty("pageId", out var idEl) || idEl.ValueKind != JsonValueKind.String || !Guid.TryParse(idEl.GetString(), out var pageId))
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "pageId must be a UUID."));
        }

        string? spaceKey = null;
        if (raw.TryGetProperty("spaceKey", out var sk) && sk.ValueKind == JsonValueKind.String)
        {
            spaceKey = Space.NormalizeKey(sk.GetString());
        }

        Guid? parentId = null;
        if (raw.TryGetProperty("parentId", out var p) && p.ValueKind != JsonValueKind.Null)
        {
            if (p.ValueKind != JsonValueKind.String || !Guid.TryParse(p.GetString(), out var pid))
            {
                return Result<JsonElement>.Failure(new Error("agent.args_invalid", "parentId must be a UUID or null."));
            }

            parentId = pid;
        }

        int? position = null;
        if (raw.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Number && pos.TryGetInt32(out var pi))
        {
            position = pi;
        }

        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanMove)
        {
            return Result<JsonElement>.Failure(WikiErrors.Forbidden);
        }

        var validate = await ValidateDestinationAsync(pageId, page.Value, spaceKey, parentId, cancellationToken).ConfigureAwait(false);
        if (!validate.IsSuccess)
        {
            return Result<JsonElement>.Failure(validate.Error!);
        }

        var normalized = JsonSerializer.SerializeToElement(new
        {
            pageId,
            expectedRevision = page.Value.Revision,
            spaceKey,
            parentId,
            position,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanMove)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        if (page.Value.Revision != arguments.GetProperty("expectedRevision").GetInt32())
        {
            return Result<AgentOperationPreview>.Failure(ETags.PreconditionFailed);
        }

        var spaceKey = arguments.TryGetProperty("spaceKey", out var sk) && sk.ValueKind == JsonValueKind.String ? sk.GetString() : null;
        Guid? parentId = arguments.TryGetProperty("parentId", out var p) && p.ValueKind == JsonValueKind.String && Guid.TryParse(p.GetString(), out var pid) ? pid : null;
        var targetSpaceKey = string.IsNullOrWhiteSpace(spaceKey) ? page.Value.SpaceKey : spaceKey;

        var fromParentTitle = await ParentTitleAsync(page.Value.ParentId, cancellationToken).ConfigureAwait(false);
        var toParentTitle = await ParentTitleAsync(parentId, cancellationToken).ConfigureAwait(false);

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            spaceKey = targetSpaceKey,
            title = page.Value.Title,
            expectedRevision = arguments.GetProperty("expectedRevision").GetInt32(),
            from = new { spaceKey = page.Value.SpaceKey, parentTitle = fromParentTitle },
            to = new { spaceKey = targetSpaceKey, parentTitle = toParentTitle },
            position = arguments.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Number ? pos.GetInt32() : (int?)null,
        });

        var summary = $"Move page \"{page.Value.Title}\" to {targetSpaceKey}" + (toParentTitle is not null ? $" under \"{toParentTitle}\"" : " (top level)");
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var expectedRevision = arguments.GetProperty("expectedRevision").GetInt32();
        string? spaceKey = arguments.TryGetProperty("spaceKey", out var sk) && sk.ValueKind == JsonValueKind.String ? sk.GetString() : null;
        Guid? parentId = arguments.TryGetProperty("parentId", out var p) && p.ValueKind == JsonValueKind.String && Guid.TryParse(p.GetString(), out var pid) ? pid : null;
        int? position = arguments.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Number ? pos.GetInt32() : null;

        var request = new MovePageRequest(spaceKey, parentId, position);
        var moved = await pages.MoveAsync(pageId, expectedRevision, request, cancellationToken).ConfigureAwait(false);
        if (!moved.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(moved.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new
        {
            pageId = moved.Value.Id,
            title = moved.Value.Title,
            revision = moved.Value.Revision,
            spaceKey = moved.Value.SpaceKey,
        });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private async Task<Result> ValidateDestinationAsync(Guid pageId, PageDto page, string? targetSpaceKey, Guid? parentId, CancellationToken ct)
    {
        var target = await spaces.LoadAsync(string.IsNullOrWhiteSpace(targetSpaceKey) ? page.SpaceKey : targetSpaceKey!, requireView: true, ct).ConfigureAwait(false);
        if (target is null)
        {
            return Result.Failure(WikiErrors.SpaceNotFound);
        }

        if (parentId is { } pid)
        {
            var parent = await pages.GetAsync(pid, ct).ConfigureAwait(false);
            if (!parent.IsSuccess || parent.Value.SpaceKey != target.Space.Key)
            {
                return Result.Failure(WikiErrors.ContentNotFound);
            }

            if (await db.Closure.AnyAsync(c => c.AncestorId == pageId && c.DescendantId == pid, ct).ConfigureAwait(false))
            {
                return Result.Failure(WikiErrors.MoveCycle);
            }

            if (!parent.Value.Rights.CanCreateChild)
            {
                return Result.Failure(WikiErrors.Forbidden);
            }
        }
        else if ((targetSpaceKey is not null && target.Space.Key != page.SpaceKey) || page.ParentId != parentId)
        {
            if (!target.CanWrite(PermissionAction.Create))
            {
                return Result.Failure(WikiErrors.Forbidden);
            }
        }

        return Result.Success();
    }

    private async Task<string?> ParentTitleAsync(Guid? parentId, CancellationToken ct)
    {
        if (parentId is not { } pid)
        {
            return null;
        }

        var parent = await pages.GetAsync(pid, ct).ConfigureAwait(false);
        return parent.IsSuccess ? parent.Value.Title : null;
    }
}