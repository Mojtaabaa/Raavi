using System.Text.Json;

namespace Raavi.Application.Abstractions.Agents;

/// <summary>Stable operation keys. Owning modules register handlers for these types.</summary>
public static class AgentOperationTypes
{
    public const string WikiPageCreate = "wiki.page.create";
    public const string WikiPageUpdate = "wiki.page.update";
    public const string WikiPageMove = "wiki.page.move";
    public const string WikiPageLabelAdd = "wiki.page.label.add";
    public const string WikiPageCustomFieldsSet = "wiki.page.custom_fields.set";
    public const string WikiPageCommentAdd = "wiki.page.comment.add";
    public const string WikiPageAppend = "wiki.page.append";
    public const string WikiPagePublish = "wiki.page.publish";
    public const string WikiPageRestrictionsSet = "wiki.page.restrictions.set";

    public const string TaskCreate = "task.create";
    public const string TaskUpdate = "task.update";
    public const string TaskAssign = "task.assign";
    public const string TaskTransition = "task.transition";
    public const string TaskCommentAdd = "task.comment.add";
    public const string TaskTimeLog = "task.time.log";

    public const string CalendarEventCreate = "calendar.event.create";
    public const string CalendarEventUpdate = "calendar.event.update";
    public const string CalendarEventCancel = "calendar.event.cancel";

    public const string ContentRelationshipCreate = "content.relationship.create";
    public const string ContentRelationshipRemove = "content.relationship.remove";
    public const string ContentGovernanceUpdate = "content.governance.update";

    public const string JiraPageLink = "jira.page.link";
    public const string JiraPageUnlink = "jira.page.unlink";
    public const string JiraPageIssueCreate = "jira.page.issue.create";

    public const string JiraTaskLink = "jira.task.link";
    public const string JiraTaskUnlink = "jira.task.unlink";
    public const string JiraTaskIssueCreate = "jira.task.issue.create";
}

/// <summary>Origin of the autonomous request (shared across MCP, integrations, workflows).</summary>
public static class AgentChannels
{
    public const string Mcp = "mcp";
    public const string Integration = "integration";
    public const string Workflow = "workflow";
    public const string Api = "api";
}

public static class AgentOperationStatus
{
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";
    public const string Committed = "Committed";
    public const string Failed = "Failed";
}

public sealed record AgentOperationPreview(string Summary, JsonElement Preview);

public sealed record AgentOperationCommitResult(JsonElement Result);

public sealed record AgentOperationListDto(IReadOnlyList<AgentOperationDto> Items, int Total);

public sealed record AgentOperationDto(
    Guid Id,
    string Channel,
    string? ClientId,
    string OperationType,
    string Status,
    string Summary,
    JsonElement Preview,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? RejectedAt,
    DateTimeOffset? CommittedAt,
    DateTimeOffset? CancelledAt,
    string? ErrorCode,
    JsonElement? Result);

public sealed record PrepareAgentOperationRequest(
    string OperationType,
    string Channel,
    string? ClientId,
    JsonElement Arguments);

public sealed record PrepareAgentOperationResult(
    Guid OperationId,
    string Summary,
    JsonElement Preview,
    DateTimeOffset ExpiresAt);

public sealed record ApproveAgentOperationRequest(string? Note);

public sealed record RejectAgentOperationRequest(string? Reason);

/// <summary>Tenant-wide agent-operation analytics (workspace administrators).</summary>
public sealed record AgentOperationTypeCountDto(string OperationType, int Count);

public sealed record AgentOperationAnalyticsDto(
    int Days,
    int TotalOperations,
    IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<string, int> ByChannel,
    IReadOnlyList<AgentOperationTypeCountDto> ByOperationType);