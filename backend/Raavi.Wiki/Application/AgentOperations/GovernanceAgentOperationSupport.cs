using System.Text.Json;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

internal static class GovernanceAgentOperationSupport
{
    public static Result<JsonElement> RequireObject(JsonElement raw) =>
        raw.ValueKind == JsonValueKind.Object
            ? Result<JsonElement>.Success(raw)
            : Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."));

    public static Result<Guid> ParseContentId(JsonElement raw, string propertyName = "sourceContentId")
    {
        if (!raw.TryGetProperty(propertyName, out var el) || el.ValueKind != JsonValueKind.String || !Guid.TryParse(el.GetString(), out var id))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", $"{propertyName} must be a UUID."));
        }

        return Result<Guid>.Success(id);
    }

    public static Result<string> ParseRelationshipType(JsonElement raw)
    {
        if (!raw.TryGetProperty("relationshipType", out var el) || el.ValueKind != JsonValueKind.String)
        {
            return Result<string>.Failure(new Error("agent.args_invalid", "relationshipType is required."));
        }

        try
        {
            return Result<string>.Success(KnowledgeRelationshipTypes.Normalize(el.GetString()));
        }
        catch (DomainException ex)
        {
            return Result<string>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }

    public static Result<UpdateGovernanceRequest> BuildGovernanceRequest(JsonElement raw)
    {
        Guid? ownerUserId = null;
        Guid? reviewOwnerUserId = null;
        bool? clearReviewOwner = null;
        DateTimeOffset? reviewAt = null;
        bool? clearReviewAt = null;
        string? classification = null;
        string? lifecycleStatus = null;
        bool? markReviewed = null;
        var any = false;

        if (raw.TryGetProperty("ownerUserId", out var ou) && ou.ValueKind == JsonValueKind.String && Guid.TryParse(ou.GetString(), out var oid))
        {
            ownerUserId = oid;
            any = true;
        }

        if (raw.TryGetProperty("reviewOwnerUserId", out var ro) && ro.ValueKind == JsonValueKind.String && Guid.TryParse(ro.GetString(), out var rid))
        {
            reviewOwnerUserId = rid;
            any = true;
        }

        if (raw.TryGetProperty("clearReviewOwner", out var cro) && cro.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            clearReviewOwner = cro.GetBoolean();
            any = true;
        }

        if (raw.TryGetProperty("reviewAt", out var ra) && ra.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(ra.GetString(), out var rat))
        {
            reviewAt = rat;
            any = true;
        }

        if (raw.TryGetProperty("clearReviewAt", out var cra) && cra.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            clearReviewAt = cra.GetBoolean();
            any = true;
        }

        if (raw.TryGetProperty("classification", out var cl) && cl.ValueKind == JsonValueKind.String)
        {
            try
            {
                classification = ContentClassifications.Normalize(cl.GetString());
                any = true;
            }
            catch (DomainException ex)
            {
                return Result<UpdateGovernanceRequest>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
            }
        }

        if (raw.TryGetProperty("lifecycleStatus", out var ls) && ls.ValueKind == JsonValueKind.String)
        {
            try
            {
                lifecycleStatus = GovernanceLifecycles.Normalize(ls.GetString());
                any = true;
            }
            catch (DomainException ex)
            {
                return Result<UpdateGovernanceRequest>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
            }
        }

        if (raw.TryGetProperty("markReviewed", out var mr) && mr.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            markReviewed = mr.GetBoolean();
            any = true;
        }

        if (!any)
        {
            return Result<UpdateGovernanceRequest>.Failure(new Error("agent.args_invalid", "Provide at least one governance field to update."));
        }

        return Result<UpdateGovernanceRequest>.Success(new UpdateGovernanceRequest(
            ownerUserId, reviewOwnerUserId, clearReviewOwner, reviewAt, clearReviewAt, classification, lifecycleStatus, markReviewed));
    }
}