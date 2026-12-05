using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageCreateAgentOperationHandler(PageService pages, SpaceService spaces) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageCreate;

    public Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        if (raw.ValueKind != JsonValueKind.Object)
        {
            return Task.FromResult(Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object.")));
        }

        if (!raw.TryGetProperty("spaceKey", out var sk) || sk.ValueKind != JsonValueKind.String)
        {
            return Task.FromResult(Result<JsonElement>.Failure(new Error("agent.args_invalid", "spaceKey is required.")));
        }

        if (!raw.TryGetProperty("title", out var titleEl) || titleEl.ValueKind != JsonValueKind.String)
        {
            return Task.FromResult(Result<JsonElement>.Failure(new Error("agent.args_invalid", "title is required.")));
        }

        var spaceKey = Space.NormalizeKey(sk.GetString());
        var title = (titleEl.GetString() ?? string.Empty).Trim();
        if (title.Length is 0 or > 500)
        {
            return Task.FromResult(Result<JsonElement>.Failure(new Error("agent.args_invalid", "title must be 1–500 characters.")));
        }

        Guid? parentId = null;
        if (raw.TryGetProperty("parentId", out var p) && p.ValueKind != JsonValueKind.Null)
        {
            if (p.ValueKind != JsonValueKind.String || !Guid.TryParse(p.GetString(), out var pid))
            {
                return Task.FromResult(Result<JsonElement>.Failure(new Error("agent.args_invalid", "parentId must be a UUID or null.")));
            }

            parentId = pid;
        }

        var publish = true;
        if (raw.TryGetProperty("publish", out var pub) && pub.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            publish = pub.GetBoolean();
        }

        var normalized = JsonSerializer.SerializeToElement(new { spaceKey, title, parentId, publish });
        return Task.FromResult(Result<JsonElement>.Success(normalized));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var spaceKey = arguments.GetProperty("spaceKey").GetString()!;
        var title = arguments.GetProperty("title").GetString()!;
        var space = await spaces.LoadAsync(spaceKey, requireView: true, cancellationToken).ConfigureAwait(false);
        if (space is null)
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanWrite(PermissionAction.Create))
        {
            return Result<AgentOperationPreview>.Failure(WikiErrors.Forbidden);
        }

        var preview = JsonSerializer.SerializeToElement(new
        {
            spaceKey,
            spaceName = space.Space.Name,
            title,
            parentId = arguments.TryGetProperty("parentId", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null,
            publish = arguments.GetProperty("publish").GetBoolean(),
        });

        var summary = $"Create page \"{title}\" in space {spaceKey}";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var spaceKey = arguments.GetProperty("spaceKey").GetString()!;
        var title = arguments.GetProperty("title").GetString()!;
        Guid? parentId = null;
        if (arguments.TryGetProperty("parentId", out var p) && p.ValueKind == JsonValueKind.String && Guid.TryParse(p.GetString(), out var pid))
        {
            parentId = pid;
        }

        var publish = arguments.GetProperty("publish").GetBoolean();
        var request = new CreatePageRequest(title, parentId, PageContentProvider.Type, Body: null, TemplateId: null, Publish: publish);
        var created = await pages.CreateAsync(spaceKey, request, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new { pageId = created.Value.Id, title = created.Value.Title, spaceKey = created.Value.SpaceKey });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}