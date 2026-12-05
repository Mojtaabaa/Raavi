using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class ContentRelationshipCreateAgentOperationHandler(
    KnowledgeRelationshipService relationships,
    PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.ContentRelationshipCreate;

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

        var target = GovernanceAgentOperationSupport.ParseContentId(raw, "targetContentId");
        if (!target.IsSuccess)
        {
            return Result<JsonElement>.Failure(target.Error!);
        }

        var type = GovernanceAgentOperationSupport.ParseRelationshipType(raw);
        if (!type.IsSuccess)
        {
            return Result<JsonElement>.Failure(type.Error!);
        }

        if (source.Value == target.Value)
        {
            return Result<JsonElement>.Failure(new Error("relationship.self", "A page cannot relate to itself.", ErrorKind.Validation));
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new
        {
            sourceContentId = source.Value,
            targetContentId = target.Value,
            relationshipType = type.Value,
        }));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var sourceId = arguments.GetProperty("sourceContentId").GetGuid();
        var targetId = arguments.GetProperty("targetContentId").GetGuid();
        var relationshipType = arguments.GetProperty("relationshipType").GetString()!;

        var source = await pages.GetAsync(sourceId, cancellationToken).ConfigureAwait(false);
        if (!source.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(source.Error!);
        }

        if (!source.Value.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var target = await pages.GetAsync(targetId, cancellationToken).ConfigureAwait(false);
        if (!target.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.ContentNotFound);
        }

        var existing = await relationships.ListAsync(sourceId, cancellationToken).ConfigureAwait(false);
        if (existing.IsSuccess && existing.Value.Any(r =>
                string.Equals(r.RelationshipType, relationshipType, StringComparison.OrdinalIgnoreCase)
                && r.TargetContentId == targetId))
        {
            return Result<AgentOperationPreview>.Failure(new Error("relationship.duplicate", "This relationship already exists.", ErrorKind.Conflict));
        }

        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId = sourceId,
            sourceContentId = sourceId,
            sourceTitle = source.Value.Title,
            sourceSpaceKey = source.Value.SpaceKey,
            targetContentId = targetId,
            targetTitle = target.Value.Title,
            targetSpaceKey = target.Value.SpaceKey,
            relationshipType,
        });

        var summary = $"Link \"{source.Value.Title}\" → \"{target.Value.Title}\" ({relationshipType})";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var sourceId = arguments.GetProperty("sourceContentId").GetGuid();
        var targetId = arguments.GetProperty("targetContentId").GetGuid();
        var relationshipType = arguments.GetProperty("relationshipType").GetString()!;

        var request = new CreateKnowledgeRelationshipRequest(relationshipType, targetId);
        var created = await relationships.CreateAsync(sourceId, request, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var dto = created.Value;
        var result = JsonSerializer.SerializeToElement(new
        {
            relationshipId = dto.Id,
            sourceContentId = sourceId,
            targetContentId = targetId,
            relationshipType = dto.RelationshipType,
        });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}