using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;
using Raavi.Integrations.Persistence;

namespace Raavi.Integrations.Connectors;

/// <summary>Authoritative Raavi Task↔Jira Issue relationship. Issue fields are cached snapshots.</summary>
public sealed class TaskIssueLink : Entity, ITenantOwned
{
    public const int MaxKeyLength = PageIssueLink.MaxKeyLength;
    public const int MaxIssueIdLength = PageIssueLink.MaxIssueIdLength;
    public const int MaxTitleLength = PageIssueLink.MaxTitleLength;
    public const int MaxStatusLength = PageIssueLink.MaxStatusLength;
    public const int MaxTypeLength = PageIssueLink.MaxTypeLength;
    public const int MaxPriorityLength = PageIssueLink.MaxPriorityLength;
    public const int MaxAssigneeLength = PageIssueLink.MaxAssigneeLength;
    public const int MaxProjectLength = PageIssueLink.MaxProjectLength;
    public const int MaxUrlLength = PageIssueLink.MaxUrlLength;
    public const int MaxErrorLength = PageIssueLink.MaxErrorLength;
    public const int MaxGlobalIdLength = PageIssueLink.MaxGlobalIdLength;

    private TaskIssueLink() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    public Guid SpaceId { get; private set; }

    public Guid ConnectorId { get; private set; }

    public string IssueId { get; private set; } = string.Empty;

    public string IssueKey { get; private set; } = string.Empty;

    public string? Summary { get; private set; }

    public string? Status { get; private set; }

    public string? IssueType { get; private set; }

    public string? Priority { get; private set; }

    public string? Assignee { get; private set; }

    public string? ProjectKey { get; private set; }

    public string? IssueUrl { get; private set; }

    public PageIssueLinkSource Source { get; private set; }

    public PageIssueLinkStatus StatusFlag { get; private set; } = PageIssueLinkStatus.Active;

    public PageIssueSyncState SyncState { get; private set; } = PageIssueSyncState.PendingRemoteLink;

    public string RemoteLinkGlobalId { get; private set; } = string.Empty;

    public string? RemoteLinkId { get; private set; }

    public DateTimeOffset? LastSyncedAt { get; private set; }

    public string? LastSyncError { get; private set; }

    public int SyncAttempts { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UnlinkedBy { get; private set; }

    public DateTimeOffset? UnlinkedAt { get; private set; }

    public static TaskIssueLink Create(
        Guid taskId,
        Guid spaceId,
        Guid connectorId,
        string issueId,
        string issueKey,
        PageIssueLinkSource source,
        string remoteLinkGlobalId,
        Guid userId,
        DateTimeOffset now,
        string? summary = null,
        string? status = null,
        string? issueType = null,
        string? priority = null,
        string? assignee = null,
        string? projectKey = null,
        string? issueUrl = null)
    {
        var link = new TaskIssueLink
        {
            TaskId = taskId,
            SpaceId = spaceId,
            ConnectorId = connectorId,
            Source = source,
            RemoteLinkGlobalId = Clamp(remoteLinkGlobalId, MaxGlobalIdLength) ?? string.Empty,
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
            SyncState = PageIssueSyncState.PendingRemoteLink,
        };
        link.ApplyIssue(issueId, issueKey, summary, status, issueType, priority, assignee, projectKey, issueUrl, now);
        if (link.RemoteLinkGlobalId.Length == 0)
        {
            throw new DomainException("jira_link.global_id_invalid", "Remote link identity is missing.");
        }

        return link;
    }

    public void ApplyIssue(
        string issueId,
        string issueKey,
        string? summary,
        string? status,
        string? issueType,
        string? priority,
        string? assignee,
        string? projectKey,
        string? issueUrl,
        DateTimeOffset now)
    {
        var id = (issueId ?? string.Empty).Trim();
        var key = (issueKey ?? string.Empty).Trim().ToUpperInvariant();
        if (id.Length is 0 or > MaxIssueIdLength || key.Length is 0 or > MaxKeyLength)
        {
            throw new DomainException("jira_link.issue_invalid", "The Jira issue identity is not valid.");
        }

        IssueId = id;
        IssueKey = key;
        Summary = Clamp(summary, MaxTitleLength);
        Status = Clamp(status, MaxStatusLength);
        IssueType = Clamp(issueType, MaxTypeLength);
        Priority = Clamp(priority, MaxPriorityLength);
        Assignee = Clamp(assignee, MaxAssigneeLength);
        ProjectKey = Clamp(projectKey, MaxProjectLength);
        IssueUrl = Clamp(issueUrl, MaxUrlLength);
        UpdatedAt = now;
    }

    public void MarkRemoteLink(string? remoteLinkId, DateTimeOffset now)
    {
        RemoteLinkId = Clamp(remoteLinkId, 64);
        SyncState = PageIssueSyncState.Synced;
        LastSyncedAt = now;
        LastSyncError = null;
        UpdatedAt = now;
    }

    public void MarkSyncFailure(string? error, DateTimeOffset now)
    {
        SyncAttempts++;
        SyncState = PageIssueSyncState.RemoteLinkFailed;
        LastSyncError = Clamp(error, MaxErrorLength);
        UpdatedAt = now;
    }

    public void MarkPending(DateTimeOffset now)
    {
        SyncState = PageIssueSyncState.PendingRemoteLink;
        UpdatedAt = now;
    }

    public void MarkUnavailable(string? error, DateTimeOffset now)
    {
        SyncState = PageIssueSyncState.IssueUnavailable;
        LastSyncError = Clamp(error, MaxErrorLength);
        UpdatedAt = now;
    }

    public void Unlink(Guid userId, DateTimeOffset now)
    {
        StatusFlag = PageIssueLinkStatus.Unlinked;
        UnlinkedBy = userId;
        UnlinkedAt = now;
        UpdatedAt = now;
    }

    private static string? Clamp(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}