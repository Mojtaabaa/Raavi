using System.Text.Json;
using System.Text.Json.Serialization;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

public enum WfField
{
    Title = 1,
    ContentType = 2,
    Label = 3,
    /// <summary>Task title (task.* triggers only).</summary>
    TaskTitle = 4,
    /// <summary>Task priority name: Lowest|Low|Normal|High|Highest.</summary>
    TaskPriority = 5,
    /// <summary>Lifecycle Open|Done (not workflow status).</summary>
    TaskLifecycle = 6,
}

public enum WfOperator
{
    Contains = 1,
    Equals = 2,
    StartsWith = 3,
    Has = 4,
}

/// <summary>One condition; all conditions of a workflow must hold (AND). Text comparisons are case-insensitive.</summary>
public sealed record WfCondition(WfField Field, WfOperator Operator, string Value);

public enum WfActionType
{
    AddLabel = 1,
    Notify = 2,
}

public enum WfRecipients
{
    Watchers = 1,
    Actor = 2,
    TaskWatchers = 3,
    TaskAssignees = 4,
}

/// <summary>An action: <c>AddLabel</c> uses <see cref="Label"/>; <c>Notify</c> uses <see cref="Recipients"/> and <see cref="Message"/>.</summary>
public sealed record WfAction(WfActionType Type, string? Label, WfRecipients? Recipients, string? Message);

public sealed record WfConditionInput(WfField Field, WfOperator Operator, string? Value);

public sealed record WfActionInput(WfActionType Type, string? Label, WfRecipients? Recipients, string? Message);

public static class WorkflowTriggers
{
    /// <summary>Time-based trigger: a current page has not been updated for <see cref="Workflow.StaleDays"/> days. Fired by a daily sweep, not by an outbox event.</summary>
    public const string Stale = "content.stale";

    /// <summary>Page and task outbox events a workflow can start from (no action re-emits them).</summary>
    public static readonly IReadOnlyList<string> All =
    [
        "content.created", "content.updated", "content.moved", "content.archived", "content.trashed", "content.published", "content.publish_requested", Stale,
        "task.created", "task.assigned", "task.completed", "task.reopened", "task.archived", "task.status.changed",
    ];

    public static readonly IReadOnlySet<string> TaskEventTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "task.created", "task.assigned", "task.completed", "task.reopened", "task.archived", "task.status.changed",
    };

    public static bool IsValid(string? trigger) => trigger is not null && All.Contains(trigger);

    public static bool IsTaskTrigger(string? trigger) => trigger is not null && TaskEventTypes.Contains(trigger);
}

internal static class WorkflowJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}

/// <summary>
/// A rule of a space (Phase 10a): <i>when</i> a page event happens and the conditions hold, run the actions. Runs asynchronously from the
/// outbox, once per event (see <see cref="WorkflowRun"/>). Only space administrators manage rules.
/// </summary>
public sealed class Workflow : Entity, ITenantOwned
{
    public const int MaxNameLength = 200;
    public const int MaxConditions = 10;
    public const int MaxActions = 5;
    public const int MaxValueLength = 200;
    public const int MaxMessageLength = 200;
    public const int MaxRunsPerHour = 100;

    private Workflow() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool Enabled { get; private set; }

    /// <summary>Only for the <c>content.stale</c> trigger: days without an update (1–3650).</summary>
    public int? StaleDays { get; private set; }

    public string Trigger { get; private set; } = string.Empty;

    public string ConditionsJson { get; private set; } = "[]";

    public string ActionsJson { get; private set; } = "[]";

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; } = 1;

    public IReadOnlyList<WfCondition> Conditions => JsonSerializer.Deserialize<List<WfCondition>>(ConditionsJson, WorkflowJson.Options) ?? [];

    public IReadOnlyList<WfAction> Actions => JsonSerializer.Deserialize<List<WfAction>>(ActionsJson, WorkflowJson.Options) ?? [];

    public static Workflow Create(Guid spaceId, string? name, bool enabled, string? trigger, int? staleDays, IReadOnlyList<WfConditionInput>? conditions, IReadOnlyList<WfActionInput>? actions, Guid userId, DateTimeOffset now)
    {
        var w = new Workflow { SpaceId = spaceId, CreatedBy = userId, CreatedAt = now, UpdatedAt = now };
        w.Set(name, enabled, trigger, staleDays, conditions ?? [], actions ?? []);
        return w;
    }

    public void Update(string? name, bool enabled, string? trigger, int? staleDays, IReadOnlyList<WfConditionInput>? conditions, IReadOnlyList<WfActionInput>? actions, DateTimeOffset now)
    {
        Set(name, enabled, trigger, staleDays, conditions ?? [], actions ?? []);
        UpdatedAt = now;
        Revision++;
    }

    private void Set(string? name, bool enabled, string? trigger, int? staleDays, IReadOnlyList<WfConditionInput> conditions, IReadOnlyList<WfActionInput> actions)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > MaxNameLength || n.Any(char.IsControl))
        {
            throw new DomainException("workflow.name_invalid", $"A workflow needs a name of 1–{MaxNameLength} characters.");
        }

        if (!WorkflowTriggers.IsValid(trigger))
        {
            throw new DomainException("workflow.trigger_invalid", "The trigger is not a supported event.");
        }

        if (trigger == WorkflowTriggers.Stale ? staleDays is not (>= 1 and <= 3650) : staleDays is not null)
        {
            throw new DomainException("workflow.stale_days_invalid", "The stale trigger needs 1–3650 days; other triggers take no day count.");
        }

        if (conditions.Count > MaxConditions)
        {
            throw new DomainException("workflow.too_many_conditions", $"A workflow can have at most {MaxConditions} conditions.");
        }

        if (actions.Count is 0 or > MaxActions)
        {
            throw new DomainException("workflow.actions_invalid", $"A workflow needs 1–{MaxActions} actions.");
        }

        var isTask = WorkflowTriggers.IsTaskTrigger(trigger);
        var cs = conditions.Select(c => ToCondition(c, isTask)).ToList();
        var acts = actions.Select(a => ToAction(a, isTask)).ToList();
        Name = n;
        Enabled = enabled;
        Trigger = trigger!;
        StaleDays = staleDays;
        ConditionsJson = JsonSerializer.Serialize(cs, WorkflowJson.Options);
        ActionsJson = JsonSerializer.Serialize(acts, WorkflowJson.Options);
    }

    private static WfCondition ToCondition(WfConditionInput c, bool isTaskTrigger)
    {
        if (!Enum.IsDefined(c.Field) || !Enum.IsDefined(c.Operator))
        {
            throw new DomainException("workflow.condition_invalid", "The condition is not supported.");
        }

        if (isTaskTrigger && c.Field is WfField.Title or WfField.ContentType or WfField.Label)
        {
            throw new DomainException("workflow.condition_invalid", "That condition field does not apply to task triggers.");
        }

        if (!isTaskTrigger && c.Field is WfField.TaskTitle or WfField.TaskPriority or WfField.TaskLifecycle)
        {
            throw new DomainException("workflow.condition_invalid", "That condition field does not apply to page triggers.");
        }

        var allowed = c.Field switch
        {
            WfField.Title or WfField.TaskTitle => new[] { WfOperator.Contains, WfOperator.Equals, WfOperator.StartsWith },
            WfField.ContentType or WfField.TaskPriority or WfField.TaskLifecycle => new[] { WfOperator.Equals },
            _ => new[] { WfOperator.Has },
        };
        var value = (c.Value ?? string.Empty).Trim();
        if (!allowed.Contains(c.Operator) || value.Length is 0 or > MaxValueLength || value.Any(char.IsControl))
        {
            throw new DomainException("workflow.condition_invalid", "The condition needs a supported operator and a value of up to 200 characters.");
        }

        if (c.Field == WfField.Label)
        {
            value = Label.Normalize(value);
        }

        if (c.Field == WfField.TaskPriority && !Enum.TryParse<WorkTaskPriority>(value, true, out _))
        {
            throw new DomainException("workflow.condition_invalid", "Task priority must be Lowest, Low, Normal, High, or Highest.");
        }

        if (c.Field == WfField.TaskLifecycle && !value.Equals("Open", StringComparison.OrdinalIgnoreCase) && !value.Equals("Done", StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("workflow.condition_invalid", "Task lifecycle must be Open or Done.");
        }

        if (c.Field == WfField.TaskLifecycle)
        {
            value = value.Equals("done", StringComparison.OrdinalIgnoreCase) ? "Done" : "Open";
        }

        if (c.Field == WfField.TaskPriority && Enum.TryParse<WorkTaskPriority>(value, true, out var p))
        {
            value = p.ToString();
        }

        return new WfCondition(c.Field, c.Operator, value);
    }

    private static WfAction ToAction(WfActionInput a, bool isTaskTrigger)
    {
        switch (a.Type)
        {
            case WfActionType.AddLabel:
                return new WfAction(a.Type, Label.Normalize(a.Label), null, null);
            case WfActionType.Notify:
                var message = (a.Message ?? string.Empty).Trim();
                if (a.Recipients is not { } r || !Enum.IsDefined(r) || message.Length is 0 or > MaxMessageLength || message.Any(char.IsControl))
                {
                    throw new DomainException("workflow.action_invalid", "A notification needs recipients and a message of up to 200 characters.");
                }

                if (isTaskTrigger && r is WfRecipients.Watchers)
                {
                    throw new DomainException("workflow.action_invalid", "Page watchers do not apply to task triggers.");
                }

                if (!isTaskTrigger && r is WfRecipients.TaskWatchers or WfRecipients.TaskAssignees)
                {
                    throw new DomainException("workflow.action_invalid", "Those recipients apply only to task triggers.");
                }

                return new WfAction(a.Type, null, r, message);
            default:
                throw new DomainException("workflow.action_invalid", "The action is not supported.");
        }
    }
}

public enum WorkflowRunStatus
{
    Succeeded = 1,
    Skipped = 2,
    Failed = 3,
}

/// <summary>
/// Log of one workflow handling one event. Unique per (workflow, event): this is what makes the at-least-once outbox idempotent, and it is
/// the run history shown to administrators. Failed runs are retried by the outbox (with back-off) and keep counting attempts.
/// </summary>
public sealed class WorkflowRun : Entity, ITenantOwned
{
    public const int MaxMessageLength = 500;

    private WorkflowRun() { }

    public Guid TenantId { get; private set; }

    public Guid WorkflowId { get; private set; }

    public Guid EventId { get; private set; }

    public string EventType { get; private set; } = string.Empty;

    public Guid? ContentId { get; private set; }

    public Guid? TaskId { get; private set; }

    public WorkflowRunStatus Status { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public int Attempts { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset FinishedAt { get; private set; }

    public static WorkflowRun Start(Guid workflowId, Guid eventId, string eventType, Guid? contentId, Guid? taskId, DateTimeOffset now) =>
        new() { WorkflowId = workflowId, EventId = eventId, EventType = eventType, ContentId = contentId, TaskId = taskId, StartedAt = now, FinishedAt = now };

    public void Finish(WorkflowRunStatus status, string message, DateTimeOffset now)
    {
        Attempts++;
        Status = status;
        Message = message.Length > MaxMessageLength ? message[..MaxMessageLength] : message;
        FinishedAt = now;
    }
}
