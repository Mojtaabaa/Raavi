using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class ContentGovernanceUpdateAgentOperationHandler(PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.ContentGovernanceUpdate;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = GovernanceAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var page = GovernanceAgentOperationSupport.ParseContentId(raw, "pageId");
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        var request = GovernanceAgentOperationSupport.BuildGovernanceRequest(raw);
        if (!request.IsSuccess)
        {
            return Result<JsonElement>.Failure(request.Error!);
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new
        {
            pageId = page.Value,
            request = request.Value,
        }, AgentGovernanceJson.Options));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var request = JsonSerializer.Deserialize<UpdateGovernanceRequest>(arguments.GetProperty("request").GetRawText(), AgentGovernanceJson.Options)!;

        var page = await pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(page.Error!);
        }

        if (!page.Value.Rights.CanEdit)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var gov = page.Value.Governance;
        var changes = BuildChanges(gov, request);
        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            spaceKey = page.Value.SpaceKey,
            title = page.Value.Title,
            changes,
        });

        var summary = changes.Count == 0
            ? $"No governance changes for \"{page.Value.Title}\""
            : $"Update governance on \"{page.Value.Title}\" ({string.Join(", ", changes.Keys)})";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var request = JsonSerializer.Deserialize<UpdateGovernanceRequest>(arguments.GetProperty("request").GetRawText(), AgentGovernanceJson.Options)!;

        var updated = await pages.UpdateGovernanceAsync(pageId, request, cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new
        {
            pageId = updated.Value.Id,
            title = updated.Value.Title,
            revision = updated.Value.Revision,
            governance = updated.Value.Governance,
        }, AgentGovernanceJson.Options);
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private static Dictionary<string, object?> BuildChanges(ContentGovernanceDto? current, UpdateGovernanceRequest request)
    {
        current ??= new ContentGovernanceDto(
            Guid.Empty, null, null, null, null, null, ContentClassifications.Internal, GovernanceLifecycles.Current, false);

        var changes = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (request.OwnerUserId is { } ou && ou != current.OwnerUserId)
        {
            changes["ownerUserId"] = new { before = current.OwnerUserId, after = ou };
        }

        if (request.ReviewOwnerUserId is { } ro)
        {
            changes["reviewOwnerUserId"] = new { before = current.ReviewOwnerUserId, after = ro };
        }
        else if (request.ClearReviewOwner == true && current.ReviewOwnerUserId is not null)
        {
            changes["reviewOwnerUserId"] = new { before = current.ReviewOwnerUserId, after = (Guid?)null };
        }

        if (request.ReviewAt is { } ra)
        {
            changes["reviewAt"] = new { before = FormatOffset(current.ReviewAt), after = FormatOffset(ra) };
        }
        else if (request.ClearReviewAt == true && current.ReviewAt is not null)
        {
            changes["reviewAt"] = new { before = FormatOffset(current.ReviewAt), after = (string?)null };
        }

        if (request.Classification is { } cl && !string.Equals(cl, current.Classification, StringComparison.Ordinal))
        {
            changes["classification"] = new { before = current.Classification, after = cl };
        }

        if (request.LifecycleStatus is { } ls && !string.Equals(ls, current.LifecycleStatus, StringComparison.Ordinal))
        {
            changes["lifecycleStatus"] = new { before = current.LifecycleStatus, after = ls };
        }

        if (request.MarkReviewed == true)
        {
            changes["markReviewed"] = new { before = current.LastReviewedAt, after = "now" };
        }

        return changes;
    }

    private static string? FormatOffset(DateTimeOffset? value) =>
        value?.ToString("O", CultureInfo.InvariantCulture);
}

internal static class AgentGovernanceJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };
}