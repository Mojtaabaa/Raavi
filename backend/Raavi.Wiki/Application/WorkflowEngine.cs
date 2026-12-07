using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Infrastructure.Messaging;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public static class WorkflowNotificationKinds
{
    public const string Workflow = "workflow";
}

/// <summary>
/// Runs the enabled workflows of a space for each page or task event (outbox handler, Phase 10a + Stage E4).
/// </summary>
public sealed class WorkflowEngine(
    WikiDbContext db,
    WikiAuthorizer authz,
    IPrincipalDirectory directory,
    ContentProviderRegistry providers,
    IClock clock,
    ApprovalService approvals,
    WikiActor actor,
    IWorkflowWebhookInvoker? webhooks = null) : IOutboxHandler
{
    public const int MaxWorkflowsPerEvent = 50;
    public const int MaxRecipients = 200;

    public bool CanHandle(string eventType) => WorkflowTriggers.IsValid(eventType) && eventType is not WorkflowTriggers.Stale and not WorkflowTriggers.ScheduleCron;

    public async Task HandleAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outboxEvent);
        var ct = cancellationToken;
        WikiEvent e;
        if (outboxEvent.Type is ApprovalEventTypes.Requested or ApprovalEventTypes.Decided)
        {
            var a = outboxEvent.Payload<ApprovalEvent>();
            e = new WikiEvent(a.SpaceId, a.ContentId, a.ActorId, a.Title, null);
        }
        else
        {
            e = outboxEvent.Payload<WikiEvent>();
        }

        var workflows = await db.Workflows.Where(w => w.SpaceId == e.SpaceId && w.Enabled && w.Trigger == outboxEvent.Type).OrderBy(w => w.CreatedAt).Take(MaxWorkflowsPerEvent).ToListAsync(ct).ConfigureAwait(false);
        Exception? failure = null;
        foreach (var w in workflows)
        {
            try
            {
                if (WorkflowTriggers.IsTaskTrigger(outboxEvent.Type))
                {
                    await RunTaskAsync(w, outboxEvent.Id, outboxEvent.Type, e, ct).ConfigureAwait(false);
                }
                else
                {
                    await RunContentAsync(w, outboxEvent.Id, outboxEvent.Type, e, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failure ??= ex;
            }
        }

        if (failure is not null)
        {
            throw failure;
        }
    }

    /// <summary>Runs one workflow for one content event.</summary>
    internal async Task RunContentAsync(Workflow w, Guid eventId, string eventType, WikiEvent e, CancellationToken ct)
    {
        var run = await BeginRunAsync(w, eventId, eventType, e.ContentId, null, ct).ConfigureAwait(false);
        if (run is null)
        {
            return;
        }

        var now = clock.UtcNow;
        if (!await CheckRateLimitAsync(w, run, ct).ConfigureAwait(false))
        {
            return;
        }

        var node = e.ContentId is { } cid ? await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == cid, ct).ConfigureAwait(false) : null;
        if (node is null || node.Status != ContentStatus.Current && eventType != WikiEventTypes.ContentTrashed && eventType != WikiEventTypes.ContentArchived)
        {
            await FinishAsync(run, WorkflowRunStatus.Skipped, "content_gone", ct).ConfigureAwait(false);
            return;
        }

        var matched = await ContentConditionsHoldAsync(w, node, ct).ConfigureAwait(false);
        var branch = matched ? w.Actions : w.ElseActions;
        if (!matched && branch.Count == 0)
        {
            await FinishAsync(run, WorkflowRunStatus.Skipped, "conditions_not_met", ct).ConfigureAwait(false);
            return;
        }

        try
        {
            var notes = new List<string>();
            foreach (var action in branch)
            {
                notes.Add(await RunContentActionAsync(w, eventId, eventType, e, node, action, now, ct).ConfigureAwait(false));
            }

            var prefix = matched ? string.Empty : "else: ";
            await FinishAsync(run, WorkflowRunStatus.Succeeded, prefix + string.Join("; ", notes), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await FailRunAsync(w, eventId, eventType, e.ContentId, null, run, now, ex, ct).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Runs one workflow for one task event.</summary>
    internal async Task RunTaskAsync(Workflow w, Guid eventId, string eventType, WikiEvent e, CancellationToken ct)
    {
        if (e.TaskId is not { } taskId)
        {
            return;
        }

        var run = await BeginRunAsync(w, eventId, eventType, e.ContentId, taskId, ct).ConfigureAwait(false);
        if (run is null)
        {
            return;
        }

        var now = clock.UtcNow;
        if (!await CheckRateLimitAsync(w, run, ct).ConfigureAwait(false))
        {
            return;
        }

        var task = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct).ConfigureAwait(false);
        if (task is null)
        {
            await FinishAsync(run, WorkflowRunStatus.Skipped, "task_gone", ct).ConfigureAwait(false);
            return;
        }

        if (eventType != WikiEventTypes.TaskArchived && task.ArchivedAt is not null)
        {
            await FinishAsync(run, WorkflowRunStatus.Skipped, "task_gone", ct).ConfigureAwait(false);
            return;
        }

        var matched = await TaskConditionsHoldAsync(w, task, ct).ConfigureAwait(false);
        var branch = matched ? w.Actions : w.ElseActions;
        if (!matched && branch.Count == 0)
        {
            await FinishAsync(run, WorkflowRunStatus.Skipped, "conditions_not_met", ct).ConfigureAwait(false);
            return;
        }

        ContentNode? linkedPage = null;
        if (task.ContentId is { } pageId)
        {
            linkedPage = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == pageId && n.Status == ContentStatus.Current, ct).ConfigureAwait(false);
        }

        try
        {
            var notes = new List<string>();
            foreach (var action in branch)
            {
                notes.Add(action.Type == WfActionType.AddLabel
                    ? linkedPage is null ? "label not added: no linked page" : await AddLabelAsync(w, linkedPage, action, now, ct).ConfigureAwait(false)
                    : action.Type == WfActionType.Notify
                        ? await NotifyTaskAsync(w, eventId, e, task, linkedPage, action, now, ct).ConfigureAwait(false)
                        : await CallWebhookAsync(w, eventId, eventType, e.SpaceId, e.ContentId, e.TaskId, action, ct).ConfigureAwait(false));
            }

            var prefix = matched ? string.Empty : "else: ";
            await FinishAsync(run, WorkflowRunStatus.Succeeded, prefix + string.Join("; ", notes), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await FailRunAsync(w, eventId, eventType, e.ContentId, taskId, run, now, ex, ct).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Stale-page sweep entry point (content only).</summary>
    internal Task RunAsync(Workflow w, Guid eventId, string eventType, WikiEvent e, CancellationToken ct) =>
        RunContentAsync(w, eventId, eventType, e, ct);

    /// <summary>UTC cron sweep: webhooks only, no page context.</summary>
    internal async Task RunScheduleAsync(Workflow w, Guid eventId, DateTimeOffset now, CancellationToken ct)
    {
        var run = await BeginRunAsync(w, eventId, WorkflowTriggers.ScheduleCron, null, null, ct).ConfigureAwait(false);
        if (run is null || !await CheckRateLimitAsync(w, run, ct).ConfigureAwait(false))
        {
            return;
        }

        var e = new WikiEvent(w.SpaceId, null, Guid.Empty, w.Name, null);
        try
        {
            var notes = new List<string>();
            foreach (var action in w.Actions)
            {
                notes.Add(action.Type switch
                {
                    WfActionType.CallWebhook => await CallWebhookAsync(w, eventId, WorkflowTriggers.ScheduleCron, w.SpaceId, null, null, action, ct).ConfigureAwait(false),
                    _ => "skipped: schedule supports webhooks only",
                });
            }

            await FinishAsync(run, WorkflowRunStatus.Succeeded, string.Join("; ", notes), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await FailRunAsync(w, eventId, WorkflowTriggers.ScheduleCron, null, null, run, now, ex, ct).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<WorkflowRun?> BeginRunAsync(Workflow w, Guid eventId, string eventType, Guid? contentId, Guid? taskId, CancellationToken ct)
    {
        var run = await db.WorkflowRuns.FirstOrDefaultAsync(r => r.WorkflowId == w.Id && r.EventId == eventId, ct).ConfigureAwait(false);
        if (run is not null && run.Status != WorkflowRunStatus.Failed)
        {
            return null;
        }

        var now = clock.UtcNow;
        if (run is null)
        {
            run = WorkflowRun.Start(w.Id, eventId, eventType, contentId, taskId, now);
            db.WorkflowRuns.Add(run);
        }

        return run;
    }

    private async Task<bool> CheckRateLimitAsync(Workflow w, WorkflowRun run, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var since = now.AddHours(-1);
        var recent = await db.WorkflowRuns.CountAsync(r => r.WorkflowId == w.Id && r.StartedAt >= since && r.Status != WorkflowRunStatus.Skipped && r.Id != run.Id, ct).ConfigureAwait(false);
        if (recent >= Workflow.MaxRunsPerHour)
        {
            await FinishAsync(run, WorkflowRunStatus.Skipped, "rate_limited", ct).ConfigureAwait(false);
            return false;
        }

        return true;
    }

    private async Task FailRunAsync(Workflow w, Guid eventId, string eventType, Guid? contentId, Guid? taskId, WorkflowRun run, DateTimeOffset now, Exception ex, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var failed = await db.WorkflowRuns.FirstOrDefaultAsync(r => r.WorkflowId == w.Id && r.EventId == eventId, ct).ConfigureAwait(false);
        if (failed is null)
        {
            failed = WorkflowRun.Start(w.Id, eventId, eventType, contentId, taskId, now);
            db.WorkflowRuns.Add(failed);
        }

        await FinishAsync(failed, WorkflowRunStatus.Failed, ex.GetType().Name + ": " + ex.Message, ct).ConfigureAwait(false);
    }

    private async Task FinishAsync(WorkflowRun run, WorkflowRunStatus status, string message, CancellationToken ct)
    {
        run.Finish(status, message, clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task<bool> ContentConditionsHoldAsync(Workflow w, ContentNode node, CancellationToken ct)
    {
        if (w.Conditions.Count == 0)
        {
            return true;
        }

        var needsCustom = w.Conditions.Any(c => c.Field == WfField.PageCustomField);
        IReadOnlyList<DbColumn> pageFields = [];
        IReadOnlyDictionary<string, System.Text.Json.JsonElement> customValues = new Dictionary<string, System.Text.Json.JsonElement>();
        if (needsCustom)
        {
            var schema = await db.SpacePageFieldSchemas.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SpaceId == node.SpaceId, ct).ConfigureAwait(false);
            pageFields = schema?.Fields ?? [];
            var row = await db.ContentPageCustomFields.AsNoTracking()
                .FirstOrDefaultAsync(r => r.ContentId == node.Id, ct).ConfigureAwait(false);
            customValues = row?.Values ?? customValues;
        }

        var hits = new List<bool>();
        foreach (var c in w.Conditions)
        {
            var ok = c.Field switch
            {
                WfField.Title => c.Operator switch
                {
                    WfOperator.Equals => string.Equals(node.Title, c.Value, StringComparison.OrdinalIgnoreCase),
                    WfOperator.StartsWith => node.Title.StartsWith(c.Value, StringComparison.OrdinalIgnoreCase),
                    _ => node.Title.Contains(c.Value, StringComparison.OrdinalIgnoreCase),
                },
                WfField.ContentType => string.Equals(node.ContentType, c.Value, StringComparison.OrdinalIgnoreCase),
                WfField.PageCustomField => EvaluatePageCustomField(c, pageFields, customValues),
                _ => await (from cl in db.ContentLabels.AsNoTracking() join l in db.Labels.AsNoTracking() on cl.LabelId equals l.Id where cl.ContentId == node.Id && l.Name == c.Value select cl.ContentId).AnyAsync(ct).ConfigureAwait(false),
            };
            hits.Add(ok);
        }

        return w.ConditionsMatchAll ? hits.All(x => x) : hits.Any(x => x);
    }

    private static bool EvaluatePageCustomField(WfCondition c, IReadOnlyList<DbColumn> pageFields, IReadOnlyDictionary<string, System.Text.Json.JsonElement> values)
    {
        if (!PageCustomFieldRules.TryParseWorkflowCondition(c.Value, out var fieldId, out var compare))
        {
            return false;
        }

        var col = pageFields.FirstOrDefault(f => f.Id == fieldId);
        return col is not null && PageCustomFieldRules.MatchesWorkflowCondition(col, values, c.Operator, compare);
    }

    private static Task<bool> TaskConditionsHoldAsync(Workflow w, WorkTask task, CancellationToken ct)
    {
        if (w.Conditions.Count == 0)
        {
            return Task.FromResult(true);
        }

        var hits = new List<bool>();
        foreach (var c in w.Conditions)
        {
            var ok = c.Field switch
            {
                WfField.TaskTitle => c.Operator switch
                {
                    WfOperator.Equals => string.Equals(task.Title, c.Value, StringComparison.OrdinalIgnoreCase),
                    WfOperator.StartsWith => task.Title.StartsWith(c.Value, StringComparison.OrdinalIgnoreCase),
                    _ => task.Title.Contains(c.Value, StringComparison.OrdinalIgnoreCase),
                },
                WfField.TaskPriority => Enum.TryParse<WorkTaskPriority>(c.Value, true, out var p) && task.Priority == p,
                WfField.TaskLifecycle => string.Equals(task.Status.ToString(), c.Value, StringComparison.Ordinal),
                _ => false,
            };
            hits.Add(ok);
        }

        return Task.FromResult(w.ConditionsMatchAll ? hits.All(x => x) : hits.Any(x => x));
    }

    private Task<string> RunContentActionAsync(Workflow w, Guid eventId, string eventType, WikiEvent e, ContentNode node, WfAction action, DateTimeOffset now, CancellationToken ct) =>
        action.Type switch
        {
            WfActionType.AddLabel => AddLabelAsync(w, node, action, now, ct),
            WfActionType.Notify => NotifyContentAsync(w, eventId, e, node, action, now, ct),
            WfActionType.RequestApproval => RequestApprovalAsync(w, node, action, ct),
            WfActionType.CallWebhook => CallWebhookAsync(w, eventId, eventType, e.SpaceId, e.ContentId, e.TaskId, action, ct),
            _ => Task.FromResult("unsupported action"),
        };

    private async Task<string> RequestApprovalAsync(Workflow w, ContentNode node, WfAction action, CancellationToken ct)
    {
        actor.ActAs(w.CreatedBy);
        var body = new ApprovalRequestBody(
            action.ApprovalNote,
            action.ApprovalMode?.ToString(),
            action.ApprovalUserIds,
            action.ApprovalGroupIds,
            null,
            null);
        var result = await approvals.RequestAsync(node.Id, body, ct).ConfigureAwait(false);
        return result.IsSuccess ? "approval requested" : result.Error!.Code;
    }

    private async Task<string> CallWebhookAsync(Workflow w, Guid eventId, string eventType, Guid spaceId, Guid? contentId, Guid? taskId, WfAction action, CancellationToken ct)
    {
        if (webhooks is null)
        {
            return "webhook skipped: unavailable";
        }

        if (action.WebhookId is not { } webhookId)
        {
            return "webhook missing id";
        }

        var data = new Dictionary<string, object> { ["workflowId"] = w.Id, ["workflowName"] = w.Name };
        if (contentId is { } cid)
        {
            data["contentId"] = cid;
        }

        if (taskId is { } tid)
        {
            data["taskId"] = tid;
        }

        return await webhooks.InvokeAsync(webhookId, spaceId, eventType, eventId, data, ct).ConfigureAwait(false);
    }

    private async Task<string> AddLabelAsync(Workflow w, ContentNode node, WfAction action, DateTimeOffset now, CancellationToken ct)
    {
        var name = Label.Normalize(action.Label);
        var label = await db.Labels.FirstOrDefaultAsync(l => l.Name == name, ct).ConfigureAwait(false);
        if (label is null)
        {
            label = Label.Create(name, w.CreatedBy, now);
            db.Labels.Add(label);
        }

        if (await db.ContentLabels.AnyAsync(cl => cl.ContentId == node.Id && cl.LabelId == label.Id, ct).ConfigureAwait(false))
        {
            return $"label '{name}' already present";
        }

        if (await db.ContentLabels.CountAsync(cl => cl.ContentId == node.Id, ct).ConfigureAwait(false) >= 100)
        {
            return $"label '{name}' not added: page has 100 labels";
        }

        db.ContentLabels.Add(ContentLabel.Create(node.Id, label.Id, w.CreatedBy, now));
        return $"label '{name}' added";
    }

    private async Task<string> NotifyContentAsync(Workflow w, Guid eventId, WikiEvent e, ContentNode node, WfAction action, DateTimeOffset now, CancellationToken ct)
    {
        var recipients = action.Recipients == WfRecipients.Actor
            ? new List<Guid> { e.ActorId }
            : await db.Watches.AsNoTracking().Where(x => x.ContentId == node.Id && x.State == WatchState.Watching).Select(x => x.UserId).Take(MaxRecipients).ToListAsync(ct).ConfigureAwait(false);
        return await SendNotificationsAsync(w, eventId, e, node.SpaceId, node.Id, node.Title, action, recipients, node, now, ct).ConfigureAwait(false);
    }

    private async Task<string> NotifyTaskAsync(Workflow w, Guid eventId, WikiEvent e, WorkTask task, ContentNode? linkedPage, WfAction action, DateTimeOffset now, CancellationToken ct)
    {
        var recipients = action.Recipients switch
        {
            WfRecipients.Actor => new List<Guid> { e.ActorId },
            WfRecipients.TaskWatchers => await db.TaskWatchers.AsNoTracking()
                .Where(x => x.TaskId == task.Id && x.State == WatchState.Watching)
                .Select(x => x.UserId).Take(MaxRecipients).ToListAsync(ct).ConfigureAwait(false),
            WfRecipients.TaskAssignees => await db.TaskAssignees.AsNoTracking()
                .Where(x => x.TaskId == task.Id && x.RemovedAt == null)
                .Select(x => x.UserId).Take(MaxRecipients).ToListAsync(ct).ConfigureAwait(false),
            _ => new List<Guid>(),
        };

        if (task.ContentId is not { } anchor || linkedPage is null)
        {
            return "notify skipped: task has no linked page";
        }

        return await SendNotificationsAsync(w, eventId, e, task.SpaceId, anchor, task.Title, action, recipients, linkedPage, now, ct).ConfigureAwait(false);
    }

    private async Task<string> SendNotificationsAsync(
        Workflow w, Guid eventId, WikiEvent e, Guid spaceId, Guid contentAnchorId, string title, WfAction action,
        List<Guid> recipients, ContentNode contentForAuthz, DateTimeOffset now, CancellationToken ct)
    {
        recipients.Remove(Guid.Empty);
        if (action.Recipients == WfRecipients.Watchers || action.Recipients == WfRecipients.TaskWatchers)
        {
            recipients.Remove(e.ActorId);
        }

        var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == spaceId, ct).ConfigureAwait(false);
        var notificationId = DeterministicId(w.Id, eventId, action.Message ?? string.Empty);
        var sent = 0;
        foreach (var userId in recipients)
        {
            var principal = await directory.GetPrincipalAsync(userId, fresh: true, ct).ConfigureAwait(false);
            var spaceRights = await authz.GetSpaceRightsAsync(space, principal, ct).ConfigureAwait(false);
            var rights = await authz.GetContentRightsAsync(contentForAuthz, spaceRights, providers.Get(contentForAuthz.ContentType), principal, ct).ConfigureAwait(false);
            var canView = rights.CanView;
            if (!canView || await db.Notifications.AnyAsync(n => n.EventId == notificationId && n.RecipientId == userId, ct).ConfigureAwait(false))
            {
                continue;
            }

            db.Notifications.Add(Notification.Create(notificationId, userId, WorkflowNotificationKinds.Workflow, spaceId, contentAnchorId, null, e.ActorId, title, action.Message ?? string.Empty, false, now));
            sent++;
        }

        return $"notified {sent} of {recipients.Count}";
    }

  private static Guid DeterministicId(Guid workflowId, Guid eventId, string message) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{workflowId:N}|{eventId:N}|{message}"))[..16]);
}