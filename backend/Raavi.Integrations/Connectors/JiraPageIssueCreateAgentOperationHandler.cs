using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;

namespace Raavi.Integrations.Connectors;

public sealed class JiraPageIssueCreateAgentOperationHandler(PageIssueLinkService links) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.JiraPageIssueCreate;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = JiraAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var pageId = JiraAgentOperationSupport.ParsePageId(raw);
        if (!pageId.IsSuccess)
        {
            return Result<JsonElement>.Failure(pageId.Error!);
        }

        var request = JiraAgentOperationSupport.BuildCreateRequest(raw);
        if (!request.IsSuccess)
        {
            return Result<JsonElement>.Failure(request.Error!);
        }

        return Result<JsonElement>.Success(JsonSerializer.SerializeToElement(new { pageId = pageId.Value, request = request.Value }, AgentJiraJson.Options));
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var request = JsonSerializer.Deserialize<CreateJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var validated = await links.ValidateCreateIssueForAgentAsync(pageId, request, cancellationToken).ConfigureAwait(false);
        if (!validated.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(validated.Error!);
        }

        var v = validated.Value;
        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId = v.PageId,
            spaceKey = v.SpaceKey,
            pageTitle = v.PageTitle,
            action = "create",
            connectorId = v.ConnectorId,
            connectorName = v.ConnectorName,
            projectKey = v.ProjectKey,
            issueTypeId = v.IssueTypeId,
            summary = v.Summary,
            description = v.Description,
            appendSourceTemplate = v.AppendSourceTemplate,
        });
        var summary = $"Create Jira issue \"{v.Summary}\" on project {v.ProjectKey} and link to \"{v.PageTitle}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var request = JsonSerializer.Deserialize<CreateJiraIssueRequest>(arguments.GetProperty("request").GetRawText(), AgentJiraJson.Options)!;
        var created = await links.CreateIssueAsync(pageId, request, cancellationToken).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(created.Error!);
        }

        var dto = created.Value;
        var result = JsonSerializer.SerializeToElement(new { linkId = dto.Id, pageId, issueKey = dto.IssueKey, issueId = dto.IssueId });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }
}

internal static class AgentJiraJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };
}