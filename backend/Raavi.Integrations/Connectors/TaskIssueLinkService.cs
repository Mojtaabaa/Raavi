using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Integrations.Persistence;
using Raavi.Infrastructure.Messaging;

namespace Raavi.Integrations.Connectors;

public sealed record TaskIssueLinkDto(
    Guid Id, Guid TaskId, Guid ConnectorId, string ConnectorName, string IssueId, string IssueKey, string? Summary, string? Status, string? IssueType,
    string? Priority, string? Assignee, string? ProjectKey, string? IssueUrl, string Source, string SyncState, DateTimeOffset CreatedAt, string? CreatedByName,
    DateTimeOffset? LastSyncedAt, string? LastSyncError);

/// <summary>Task↔Jira relationships (Stage D4). Authz via <see cref="ITaskJiraLinkScope"/>.</summary>
public sealed class TaskIssueLinkService(
    IntegrationsDbContext db,
    JiraIssueClient jira,
    ITaskJiraLinkScope tasks,
    ITenantUrlResolver urls,
    IPrincipalDirectory directory,
    ITenantContext tenant,
    ICurrentUser current,
    IClock clock,
    ITenantJobScheduler jobs)
{
    public static readonly Error NotFound = new("jira_link.not_found", "Link not found.", ErrorKind.NotFound);
    public static readonly Error TaskNotFound = new("task.not_found", "Task not found.", ErrorKind.NotFound);
    public static readonly Error Forbidden = new("jira_link.forbidden", "You are not allowed to change links on this task.", ErrorKind.Forbidden);
    public static readonly Error Duplicate = new("jira_link.duplicate", "This task is already linked to that Jira issue.", ErrorKind.Conflict);
    public static readonly Error NotJira = new("jira_link.not_jira", "Choose an enabled Jira connector.", ErrorKind.Validation);

    public sealed record JiraTaskLinkAgentPreview(
        Guid TaskId, string TaskTitle, string? SpaceKey, Guid ConnectorId, string ConnectorName,
        string IssueId, string IssueKey, string? Summary, string? Status, string? IssueType, string? ProjectKey);

    public sealed record JiraTaskUnlinkAgentPreview(
        Guid TaskId, string TaskTitle, string? SpaceKey, Guid LinkId, Guid ConnectorId, string ConnectorName,
        string IssueKey, string? Summary, string? Status);

    public sealed record JiraTaskCreateIssueAgentPreview(
        Guid TaskId, string TaskTitle, string? SpaceKey, Guid ConnectorId, string ConnectorName,
        string ProjectKey, string IssueTypeId, string Summary, string? Description, bool AppendSourceTemplate);

    /// <summary>Agent prepare: authorize task, resolve issue in Jira (read-only). Does not persist links.</summary>
    public async Task<Result<JiraTaskLinkAgentPreview>> ValidateLinkExistingForAgentAsync(Guid taskId, LinkJiraIssueRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var task = await RequireTaskAsync(taskId, requireEdit: true, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result<JiraTaskLinkAgentPreview>.Failure(task.Error!);
        }

        var connector = await LoadJiraAsync(request.ConnectorId, ct).ConfigureAwait(false);
        if (!connector.IsSuccess)
        {
            return Result<JiraTaskLinkAgentPreview>.Failure(connector.Error!);
        }

        var detail = await jira.GetIssueAsync(connector.Value, request.IssueKeyOrId, ct).ConfigureAwait(false);
        if (!detail.IsSuccess)
        {
            return Result<JiraTaskLinkAgentPreview>.Failure(detail.Error!);
        }

        var duplicate = await db.TaskIssueLinks.AsNoTracking().AnyAsync(
            l => l.TaskId == taskId && l.ConnectorId == connector.Value.Id && l.IssueId == detail.Value.Id && l.StatusFlag == PageIssueLinkStatus.Active, ct).ConfigureAwait(false);
        if (duplicate)
        {
            return Result<JiraTaskLinkAgentPreview>.Failure(Duplicate);
        }

        return Result<JiraTaskLinkAgentPreview>.Success(new JiraTaskLinkAgentPreview(
            taskId, task.Value.Title, task.Value.SpaceKey, connector.Value.Id, connector.Value.Name,
            detail.Value.Id, detail.Value.Key, detail.Value.Summary, detail.Value.Status, detail.Value.IssueType, detail.Value.ProjectKey));
    }

    /// <summary>Agent prepare: authorize and resolve active link row (no mutation).</summary>
    public async Task<Result<JiraTaskUnlinkAgentPreview>> ValidateUnlinkForAgentAsync(Guid taskId, Guid linkId, CancellationToken ct)
    {
        var task = await RequireTaskAsync(taskId, requireEdit: true, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result<JiraTaskUnlinkAgentPreview>.Failure(task.Error!);
        }

        var link = await db.TaskIssueLinks.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == linkId && l.TaskId == taskId && l.StatusFlag == PageIssueLinkStatus.Active, ct).ConfigureAwait(false);
        if (link is null)
        {
            return Result<JiraTaskUnlinkAgentPreview>.Failure(NotFound);
        }

        var connector = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(c => c.Id == link.ConnectorId, ct).ConfigureAwait(false);
        var connectorName = connector?.Name ?? string.Empty;
        return Result<JiraTaskUnlinkAgentPreview>.Success(new JiraTaskUnlinkAgentPreview(
            taskId, task.Value.Title, task.Value.SpaceKey, linkId, link.ConnectorId, connectorName,
            link.IssueKey, link.Summary, link.Status));
    }

    /// <summary>Agent prepare: same validation as <see cref="CreateIssueAsync"/> without Jira create or Raavi persist.</summary>
    public async Task<Result<JiraTaskCreateIssueAgentPreview>> ValidateCreateIssueForAgentAsync(Guid taskId, CreateJiraIssueRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var task = await RequireTaskAsync(taskId, requireEdit: true, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(task.Error!);
        }

        var connector = await LoadJiraAsync(request.ConnectorId, ct).ConfigureAwait(false);
        if (!connector.IsSuccess)
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(connector.Error!);
        }

        var projectKey = (request.ProjectKey ?? string.Empty).Trim();
        if (projectKey.Length is 0 or > 64)
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(new Error("jira.project_invalid", "Project key is required.", ErrorKind.Validation));
        }

        var issueTypeId = (request.IssueTypeId ?? string.Empty).Trim();
        if (issueTypeId.Length is 0 or > 64)
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(new Error("jira.issuetype_invalid", "Issue type id is required.", ErrorKind.Validation));
        }

        var summary = string.IsNullOrWhiteSpace(request.Summary) ? request.Quote?.Exact : request.Summary;
        if (string.IsNullOrWhiteSpace(summary))
        {
            summary = task.Value.Title;
        }

        if (string.IsNullOrWhiteSpace(summary))
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(new Error("jira.summary_required", "A summary is required.", ErrorKind.Validation));
        }

        var types = await jira.IssueTypesAsync(connector.Value, projectKey, ct).ConfigureAwait(false);
        if (!types.IsSuccess)
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(types.Error!);
        }

        if (!types.Value.Any(t => string.Equals(t.Id, issueTypeId, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<JiraTaskCreateIssueAgentPreview>.Failure(new Error("jira.issuetype_invalid", "Issue type is not valid for this project.", ErrorKind.Validation));
        }

        var description = BuildDescription(request.Description, request.AppendSourceTemplate != false, task.Value);
        return Result<JiraTaskCreateIssueAgentPreview>.Success(new JiraTaskCreateIssueAgentPreview(
            taskId, task.Value.Title, task.Value.SpaceKey, connector.Value.Id, connector.Value.Name,
            projectKey, issueTypeId, summary.Trim(), description, request.AppendSourceTemplate != false));
    }

    public async Task<Result<IReadOnlyList<TaskIssueLinkDto>>> ListForTaskAsync(Guid taskId, CancellationToken ct)
    {
        var scope = await tasks.ResolveAsync(taskId, requireEdit: false, ct).ConfigureAwait(false);
        if (!scope.IsSuccess)
        {
            return Result<IReadOnlyList<TaskIssueLinkDto>>.Failure(scope.Error!);
        }

        var rows = await db.TaskIssueLinks.AsNoTracking()
            .Where(l => l.TaskId == taskId && l.StatusFlag == PageIssueLinkStatus.Active)
            .OrderByDescending(l => l.CreatedAt)
            .Take(50)
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskIssueLinkDto>>.Success(await ToDtosAsync(rows, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskIssueLinkDto>> CreateIssueAsync(Guid taskId, CreateJiraIssueRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var task = await RequireTaskAsync(taskId, requireEdit: true, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(task.Error!);
        }

        var connector = await LoadJiraAsync(request.ConnectorId, ct).ConfigureAwait(false);
        if (!connector.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(connector.Error!);
        }

        var summary = string.IsNullOrWhiteSpace(request.Summary) ? task.Value.Title : request.Summary;
        if (string.IsNullOrWhiteSpace(summary))
        {
            return Result<TaskIssueLinkDto>.Failure(new Error("jira.summary_required", "A summary is required.", ErrorKind.Validation));
        }

        var description = BuildDescription(request.Description, request.AppendSourceTemplate != false, task.Value);
        using var fieldsDoc = BuildCreateFields(request.ProjectKey, request.IssueTypeId, summary.Trim(), description, request.ExtraFields);
        var fields = fieldsDoc.RootElement.GetProperty("fields").Clone();
        var created = await jira.CreateIssueAsync(connector.Value, fields, ct).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(created.Error!);
        }

        return await PersistLinkAsync(
            task.Value, connector.Value, created.Value.Id, created.Value.Key, created.Value.Url,
            PageIssueLinkSource.CreatedFromRaavi, summary.Trim(), status: "Open", issueType: null, ct).ConfigureAwait(false);
    }

    public async Task<Result<TaskIssueLinkDto>> LinkExistingAsync(Guid taskId, LinkJiraIssueRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var task = await RequireTaskAsync(taskId, requireEdit: true, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(task.Error!);
        }

        var connector = await LoadJiraAsync(request.ConnectorId, ct).ConfigureAwait(false);
        if (!connector.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(connector.Error!);
        }

        var detail = await jira.GetIssueAsync(connector.Value, request.IssueKeyOrId, ct).ConfigureAwait(false);
        if (!detail.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(detail.Error!);
        }

        var existing = await db.TaskIssueLinks.FirstOrDefaultAsync(
            l => l.TaskId == taskId && l.ConnectorId == connector.Value.Id && l.IssueId == detail.Value.Id && l.StatusFlag == PageIssueLinkStatus.Active, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            return Result<TaskIssueLinkDto>.Success((await ToDtosAsync([existing], ct).ConfigureAwait(false))[0]);
        }

        return await PersistLinkAsync(
            task.Value, connector.Value, detail.Value.Id, detail.Value.Key, detail.Value.Url,
            PageIssueLinkSource.LinkedExistingIssue, detail.Value.Summary, detail.Value.Status, detail.Value.IssueType, ct,
            detail.Value.Priority, detail.Value.Assignee, detail.Value.ProjectKey).ConfigureAwait(false);
    }

    public async Task<Result> UnlinkAsync(Guid taskId, Guid linkId, CancellationToken ct)
    {
        var task = await RequireTaskAsync(taskId, requireEdit: true, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result.Failure(task.Error!);
        }

        var link = await db.TaskIssueLinks.FirstOrDefaultAsync(l => l.Id == linkId && l.TaskId == taskId && l.StatusFlag == PageIssueLinkStatus.Active, ct).ConfigureAwait(false);
        if (link is null)
        {
            return Result.Failure(NotFound);
        }

        link.Unlink(current.UserId, clock.UtcNow);
        PublishEvent("jira.task_issue_unlinked", link, task.Value);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        if (link.RemoteLinkId is not null)
        {
            var connector = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(c => c.Id == link.ConnectorId, ct).ConfigureAwait(false);
            if (connector is not null)
            {
                await jira.DeleteRemoteLinkAsync(connector, link.IssueId, link.RemoteLinkId, ct).ConfigureAwait(false);
            }
        }

        return Result.Success();
    }

    public async Task<Result<TaskIssueLinkDto>> RefreshAsync(Guid taskId, Guid linkId, CancellationToken ct)
    {
        var task = await RequireTaskAsync(taskId, requireEdit: false, ct).ConfigureAwait(false);
        if (!task.IsSuccess)
        {
            return Result<TaskIssueLinkDto>.Failure(task.Error!);
        }

        var link = await db.TaskIssueLinks.FirstOrDefaultAsync(l => l.Id == linkId && l.TaskId == taskId && l.StatusFlag == PageIssueLinkStatus.Active, ct).ConfigureAwait(false);
        if (link is null)
        {
            return Result<TaskIssueLinkDto>.Failure(NotFound);
        }

        var connector = await db.IssueConnectors.FirstOrDefaultAsync(c => c.Id == link.ConnectorId, ct).ConfigureAwait(false);
        if (connector is null)
        {
            return Result<TaskIssueLinkDto>.Failure(IssueConnectorService.NotFound);
        }

        var detail = await jira.GetIssueAsync(connector, link.IssueKey, ct).ConfigureAwait(false);
        if (!detail.IsSuccess)
        {
            link.MarkUnavailable(detail.Error!.Code, clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskIssueLinkDto>.Failure(detail.Error);
        }

        link.ApplyIssue(detail.Value.Id, detail.Value.Key, detail.Value.Summary, detail.Value.Status, detail.Value.IssueType,
            detail.Value.Priority, detail.Value.Assignee, detail.Value.ProjectKey, detail.Value.Url, clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        if (link.SyncState is not PageIssueSyncState.Synced)
        {
            link.MarkPending(clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await SyncRemoteLinkAsync(link.Id, ct).ConfigureAwait(false);
        }

        var fresh = await db.TaskIssueLinks.AsNoTracking().FirstAsync(l => l.Id == linkId, ct).ConfigureAwait(false);
        return Result<TaskIssueLinkDto>.Success((await ToDtosAsync([fresh], ct).ConfigureAwait(false))[0]);
    }

    public async Task SyncRemoteLinkAsync(Guid linkId, CancellationToken ct)
    {
        var link = await db.TaskIssueLinks.FirstOrDefaultAsync(l => l.Id == linkId && l.StatusFlag == PageIssueLinkStatus.Active, ct).ConfigureAwait(false);
        if (link is null || link.SyncState is PageIssueSyncState.Synced)
        {
            return;
        }

        var scope = await tasks.ResolveAsync(link.TaskId, requireEdit: false, ct).ConfigureAwait(false);
        var connector = await db.IssueConnectors.FirstOrDefaultAsync(c => c.Id == link.ConnectorId, ct).ConfigureAwait(false);
        if (!scope.IsSuccess || connector is null)
        {
            link.MarkSyncFailure("task_or_connector_missing", clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return;
        }

        var baseUrl = await urls.GetCanonicalUrlAsync(tenant.Tenant.TenantId, ct).ConfigureAwait(false);
        if (baseUrl is null)
        {
            link.MarkSyncFailure("canonical_url_missing", clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return;
        }

        var taskUrl = $"{baseUrl.ToString().TrimEnd('/')}/spaces/{scope.Value.SpaceKey}/tasks?task={link.TaskId:D}";
        var remote = await jira.UpsertRemoteLinkAsync(connector, link.IssueKey, link.RemoteLinkGlobalId, scope.Value.Title, taskUrl, ct).ConfigureAwait(false);
        if (remote.IsSuccess)
        {
            link.MarkRemoteLink(remote.Value.Id, clock.UtcNow);
        }
        else
        {
            link.MarkSyncFailure(string.IsNullOrWhiteSpace(remote.Error!.Message) ? remote.Error.Code : $"{remote.Error.Code}: {remote.Error.Message}", clock.UtcNow);
            PublishEvent("jira.task_relationship_sync_failed", link, scope.Value);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task<Result<TaskIssueLinkDto>> PersistLinkAsync(
        TaskJiraLinkTarget task,
        IssueConnector connector,
        string issueId,
        string issueKey,
        string issueUrl,
        PageIssueLinkSource source,
        string? summary,
        string? status,
        string? issueType,
        CancellationToken ct,
        string? priority = null,
        string? assignee = null,
        string? projectKey = null)
    {
        var globalId = $"raavi:task:{tenant.Tenant.TenantId:N}:{task.TaskId:N}";
        try
        {
            var link = TaskIssueLink.Create(
                task.TaskId, task.SpaceId, connector.Id, issueId, issueKey, source, globalId, current.UserId, clock.UtcNow,
                summary, status, issueType, priority, assignee, projectKey, issueUrl);
            db.TaskIssueLinks.Add(link);
            PublishEvent("jira.task_issue_linked", link, task);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            jobs.Enqueue<TaskIssueRemoteLinkJob, TaskIssueRemoteLinkArgs>(new TaskIssueRemoteLinkArgs(link.Id));
            await SyncRemoteLinkAsync(link.Id, ct).ConfigureAwait(false);
            var fresh = await db.TaskIssueLinks.AsNoTracking().FirstAsync(l => l.Id == link.Id, ct).ConfigureAwait(false);
            return Result<TaskIssueLinkDto>.Success((await ToDtosAsync([fresh], ct).ConfigureAwait(false))[0]);
        }
        catch (DomainException ex)
        {
            return Result<TaskIssueLinkDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateException)
        {
            return Result<TaskIssueLinkDto>.Failure(Duplicate);
        }
    }

    private void PublishEvent(string type, TaskIssueLink link, TaskJiraLinkTarget task)
    {
        var payload = new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["tenantId"] = tenant.Tenant.TenantId.ToString("D"),
            ["connectorId"] = link.ConnectorId.ToString("D"),
            ["issueId"] = link.IssueId,
            ["issueKey"] = link.IssueKey,
            ["taskId"] = link.TaskId.ToString("D"),
            ["spaceId"] = link.SpaceId.ToString("D"),
            ["taskTitle"] = task.Title,
            ["source"] = link.Source.ToString(),
            ["actorId"] = current.IsAuthenticated ? current.UserId.ToString("D") : null,
            ["syncState"] = link.SyncState.ToString(),
        };
        db.Outbox.Add(OutboxMessage.Create(tenant.Tenant.TenantId, type, payload, clock.UtcNow));
    }

    private async Task<Result<IssueConnector>> LoadJiraAsync(Guid connectorId, CancellationToken ct)
    {
        var c = await db.IssueConnectors.FirstOrDefaultAsync(x => x.Id == connectorId, ct).ConfigureAwait(false);
        if (c is null)
        {
            return Result<IssueConnector>.Failure(IssueConnectorService.NotFound);
        }

        if (c.Kind != IssueConnectorKind.Jira || !c.Enabled)
        {
            return Result<IssueConnector>.Failure(NotJira);
        }

        return Result<IssueConnector>.Success(c);
    }

    private async Task<Result<TaskJiraLinkTarget>> RequireTaskAsync(Guid taskId, bool requireEdit, CancellationToken ct)
    {
        var scope = await tasks.ResolveAsync(taskId, requireEdit, ct).ConfigureAwait(false);
        if (!scope.IsSuccess)
        {
            return scope.Error!.Code == Forbidden.Code
                ? Result<TaskJiraLinkTarget>.Failure(Forbidden)
                : Result<TaskJiraLinkTarget>.Failure(TaskNotFound);
        }

        return scope;
    }

    private async Task<IReadOnlyList<TaskIssueLinkDto>> ToDtosAsync(List<TaskIssueLink> links, CancellationToken ct)
    {
        if (links.Count == 0)
        {
            return [];
        }

        var connectorIds = links.Select(l => l.ConnectorId).Distinct().ToList();
        var connectorNames = await db.IssueConnectors.AsNoTracking().Where(c => connectorIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct).ConfigureAwait(false);
        var userIds = links.Select(l => l.CreatedBy).Distinct().ToList();
        var names = await directory.GetUserNamesAsync(userIds, ct).ConfigureAwait(false);
        return links.Select(l => new TaskIssueLinkDto(
            l.Id, l.TaskId, l.ConnectorId, connectorNames.GetValueOrDefault(l.ConnectorId, string.Empty), l.IssueId, l.IssueKey, l.Summary, l.Status, l.IssueType,
            l.Priority, l.Assignee, l.ProjectKey, l.IssueUrl, l.Source.ToString(), l.SyncState.ToString(), l.CreatedAt, names.GetValueOrDefault(l.CreatedBy),
            l.LastSyncedAt, l.LastSyncError)).ToList();
    }

    private static string BuildDescription(string? userDescription, bool appendTemplate, TaskJiraLinkTarget task)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(userDescription))
        {
            sb.Append(userDescription.Trim());
        }

        if (!appendTemplate)
        {
            return sb.ToString();
        }

        const string marker = "----\nCreated from Raavi";
        if (sb.ToString().Contains(marker, StringComparison.Ordinal))
        {
            return sb.ToString();
        }

        if (sb.Length > 0)
        {
            sb.Append("\n\n");
        }

        sb.Append(marker).Append('\n');
        sb.Append("Task: ").Append(task.Title).Append('\n');
        sb.Append("Task ID: ").Append(task.TaskId.ToString("D")).Append('\n');
        sb.Append("Space: ").Append(task.SpaceKey).Append('\n');
        return sb.ToString();
    }

    private static JsonDocument BuildCreateFields(string projectKey, string issueTypeId, string summary, string description, Dictionary<string, JsonElement>? extra)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("fields");
            writer.WriteStartObject("project");
            writer.WriteString("key", projectKey);
            writer.WriteEndObject();
            writer.WriteStartObject("issuetype");
            writer.WriteString("id", issueTypeId);
            writer.WriteEndObject();
            writer.WriteString("summary", summary);
            if (!string.IsNullOrWhiteSpace(description))
            {
                writer.WriteString("description", description);
            }

            if (extra is not null)
            {
                foreach (var (k, v) in extra)
                {
                    writer.WritePropertyName(k);
                    v.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        stream.Position = 0;
        return JsonDocument.Parse(stream);
    }
}

public sealed record TaskIssueRemoteLinkArgs(Guid LinkId);

public sealed class TaskIssueRemoteLinkJob(TaskIssueLinkService links) : ITenantJob<TaskIssueRemoteLinkArgs>
{
    public Task ExecuteAsync(TaskIssueRemoteLinkArgs args, CancellationToken cancellationToken) =>
        links.SyncRemoteLinkAsync(args.LinkId, cancellationToken);
}