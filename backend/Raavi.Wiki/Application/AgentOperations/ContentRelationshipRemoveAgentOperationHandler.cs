using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class ContentRelationshipRemoveAgentOperationHandler(
    KnowledgeRelationshipService relationships,
    PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.ContentRelationshipRemove;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = GovernanceAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var source = GovernanceAgentOperationSupport.ParseContentId(raw, "sourceContentId");
        if (!source.IsSuccess)
        {
            return Result<JsonElement>.Failure(source.Error!);
        }

        if (!raw.TryGetProperty("relationshipId", out var rid) || rid.ValueKind != JsonValueKind.String || !Guid.TryParse(rid.GetString(), out var relationshipId))
        {
            return Result<JsonElement>.Failure(new Error("agent.args_invalid", "relationshipId must be a UUID."));
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new
        {
            sourceContentId = source.Value,
            relationshipId,
        }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var sourceId = arguments.GetProperty("sourceContentId").GetGuid();
        var relationshipId = arguments.GetProperty("relationshipId").GetGuid();

        var source = await pages.GetAsync(sourceId, cancellationToken).ConfigureAwait(false);
        if (!source.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(source.Error!);
        }

        if (!source.Value.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var list = await relationships.ListAsync(sourceId, cancellationToken).ConfigureAwait(false);
        if (!list.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(list.Error!);
        }

        var edge = list.Value.FirstOrDefault(r => r.Id == relationshipId);
        if (edge is null)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.ContentNotFound);
        }

        if (!edge.CanRemove)
        {
            return Result<AgentOperationPreview>.Failure(new Error("relationship.not_manual", "System or integration relationships cannot be removed here.", ErrorKind.Conflict));
        }

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId = sourceId,
            sourceContentId = sourceId,
            sourceTitle = source.Value.Title,
            sourceSpaceKey = source.Value.SpaceKey,
            relationshipId,
            relationshipType = edge.RelationshipType,
            targetContentId = edge.TargetContentId,
            targetTitle = edge.Title,
            targetSpaceKey = edge.SpaceKey,
        });

        var targetLabel = edge.Title ?? edge.TargetExternalKey ?? relationshipId.ToString();
        var summary = $"Remove {edge.RelationshipType} link from \"{source.Value.Title}\" → \"{targetLabel}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var sourceId = arguments.GetProperty("sourceContentId").GetGuid();
        var relationshipId = arguments.GetProperty("relationshipId").GetGuid();

        var removed = await relationships.RemoveAsync(sourceId, relationshipId, cancellationToken).ConfigureAwait(false);
        if (!removed.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(removed.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { sourceContentId = sourceId, relationshipId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}