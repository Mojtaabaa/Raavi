using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

public enum WorkTaskStatus
{
    Open = 1,
    Done = 2,
}

public enum WorkTaskPriority
{
    Lowest = 1,
    Low = 2,
    Normal = 3,
    High = 4,
    Highest = 5,
}

/// <summary>Who may see a task beyond space membership (Task Management 2.0).</summary>
public enum WorkTaskVisibility
{
    Organizational = 1,
    Confidential = 2,
}

public static class TaskDisplayNumber
{
    public const string Prefix = "TASK-";

    public static string Format(int number) => $"{Prefix}{number}";
}

/// <summary>Assignment roles on a native task (ADR-056).</summary>
public static class TaskAssigneeRoles
{
    public const string Responsible = "Responsible";
    public const string Contributor = "Contributor";
    public const string Reviewer = "Reviewer";
    public const string Approver = "Approver";
    public const string Observer = "Observer";
    public const int MaxLength = 32;

    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        Responsible, Contributor, Reviewer, Approver, Observer,
    };

    public static string Normalize(string? role)
    {
        var r = (role ?? string.Empty).Trim();
        foreach (var known in All)
        {
            if (string.Equals(known, r, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        throw new DomainException("task.role_invalid", "Assignment role is not valid.");
    }
}

/// <summary>
/// A task of a space (Phase 9a + ADR-056): title, notes, optional assignees, due/start dates, estimates, optional page link.
/// Permissions come from the space (read = View; create/edit/delete = Edit; an assignee may complete or reopen).
/// </summary>
public sealed class WorkTask : Entity, ITenantOwned
{
    public const int MaxTitleLength = 300;
    public const int MaxNotesLength = 4000;
    public const int MaxParentDepth = 8;

    private WorkTask() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    /// <summary>Optional tenant category for organizational routing (Task Management 2.0).</summary>
    public Guid? PrimaryCategoryId { get; private set; }

    /// <summary>Tenant-unique display number (<see cref="TaskDisplayNumber"/>).</summary>
    public int Number { get; private set; }

    public WorkTaskVisibility Visibility { get; private set; } = WorkTaskVisibility.Organizational;

    /// <summary>Optional page of the same space the task is about.</summary>
    public Guid? ContentId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    public WorkTaskStatus Status { get; private set; } = WorkTaskStatus.Open;

    public WorkTaskPriority Priority { get; private set; } = WorkTaskPriority.Normal;

    /// <summary>Denormalized primary Responsible (9a dual-read/write).</summary>
    public Guid? AssigneeId { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public DateOnly? StartDate { get; private set; }

    public Guid? ParentTaskId { get; private set; }

    /// <summary>When set, this row was materialized from a recurring series (Stage E2).</summary>
    public Guid? RecurrenceSeriesId { get; private set; }

    /// <summary>Occurrence date (yyyy-MM-dd) for this materialized instance.</summary>
    public string? RecurrenceOccurrence { get; private set; }

    public int? OriginalEstimateMinutes { get; private set; }

    public int? RemainingEstimateMinutes { get; private set; }

    /// <summary>Denormalized sum of time entries (B5 writes; B1 column).</summary>
    public int? ActualSpentMinutes { get; private set; }

    /// <summary>0–100 manual progress (checklists may derive later).</summary>
    public byte? ProgressPercent { get; private set; }

    /// <summary>When true, Complete fails if any non-archived Open child exists.</summary>
    public bool BlockCompleteWhenOpenChildren { get; private set; } = true;

    /// <summary>When true, Complete fails if any required checklist item is incomplete.</summary>
    public bool BlockCompleteWhenMandatoryIncomplete { get; private set; } = true;

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public Guid? CompletedBy { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Optional SLA resolve-by clock (Stage E4 extension point).</summary>
    public DateTimeOffset? SlaResolveBy { get; private set; }

    /// <summary>Set when <see cref="SlaResolveBy"/> elapses on an open task.</summary>
    public DateTimeOffset? SlaBreachedAt { get; private set; }

    /// <summary>Pinned workflow definition (Stage C1).</summary>
    public Guid? WorkflowDefinitionId { get; private set; }

    public int? WorkflowVersion { get; private set; }

    public Guid? StatusId { get; private set; }

    public int Revision { get; private set; } = 1;

    public static WorkTask Create(
        Guid spaceId,
        Guid? contentId,
        string title,
        string? notes,
        Guid? assigneeId,
        DateOnly? dueDate,
        Guid userId,
        DateTimeOffset now,
        WorkTaskPriority priority = WorkTaskPriority.Normal,
        DateOnly? startDate = null,
        Guid? parentTaskId = null,
        int? originalEstimateMinutes = null,
        int? remainingEstimateMinutes = null,
        byte? progressPercent = null,
        bool blockCompleteWhenOpenChildren = true,
        bool blockCompleteWhenMandatoryIncomplete = true)
    {
        var t = new WorkTask
        {
            SpaceId = spaceId,
            ContentId = contentId,
            AssigneeId = assigneeId,
            DueDate = dueDate,
            StartDate = startDate,
            ParentTaskId = parentTaskId,
            Priority = priority,
            OriginalEstimateMinutes = NormalizeEstimate(originalEstimateMinutes),
            RemainingEstimateMinutes = NormalizeEstimate(remainingEstimateMinutes ?? originalEstimateMinutes),
            ProgressPercent = NormalizeProgress(progressPercent),
            BlockCompleteWhenOpenChildren = blockCompleteWhenOpenChildren,
            BlockCompleteWhenMandatoryIncomplete = blockCompleteWhenMandatoryIncomplete,
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        t.SetText(title, notes);
        return t;
    }

    public void Update(
        Guid? contentId,
        string title,
        string? notes,
        Guid? assigneeId,
        DateOnly? dueDate,
        DateTimeOffset now,
        WorkTaskPriority? priority = null,
        DateOnly? startDate = null,
        bool setStartDate = false,
        Guid? parentTaskId = null,
        bool setParent = false,
        int? originalEstimateMinutes = null,
        bool setOriginalEstimate = false,
        int? remainingEstimateMinutes = null,
        bool setRemainingEstimate = false,
        byte? progressPercent = null,
        bool setProgress = false,
        bool? blockCompleteWhenOpenChildren = null,
        bool? blockCompleteWhenMandatoryIncomplete = null)
    {
        SetText(title, notes);
        ContentId = contentId;
        AssigneeId = assigneeId;
        DueDate = dueDate;
        if (priority is { } p)
        {
            Priority = p;
        }

        if (setStartDate)
        {
            StartDate = startDate;
        }

        if (setParent)
        {
            if (parentTaskId == Id)
            {
                throw new DomainException("task.parent_invalid", "A task cannot be its own parent.");
            }

            ParentTaskId = parentTaskId;
        }

        if (setOriginalEstimate)
        {
            OriginalEstimateMinutes = NormalizeEstimate(originalEstimateMinutes);
        }

        if (setRemainingEstimate)
        {
            RemainingEstimateMinutes = NormalizeEstimate(remainingEstimateMinutes);
        }

        if (setProgress)
        {
            ProgressPercent = NormalizeProgress(progressPercent);
        }

        if (blockCompleteWhenOpenChildren is { } block)
        {
            BlockCompleteWhenOpenChildren = block;
        }

        if (blockCompleteWhenMandatoryIncomplete is { } blockMandatory)
        {
            BlockCompleteWhenMandatoryIncomplete = blockMandatory;
        }

        Touch(now);
    }

    /// <summary>Promote to a root task (clear parent) without losing other fields.</summary>
    public void ClearParent(DateTimeOffset now)
    {
        ParentTaskId = null;
        Touch(now);
    }

    public bool IsRecurrenceInstance => RecurrenceSeriesId is not null;

    public void MarkRecurrenceInstance(Guid seriesTaskId, string occurrenceDate, DateTimeOffset now)
    {
        if (occurrenceDate.Length != 10)
        {
            throw new DomainException("task.recurrence_invalid", "Occurrence date is not valid.");
        }

        RecurrenceSeriesId = seriesTaskId;
        RecurrenceOccurrence = occurrenceDate;
        Touch(now);
    }

    public void SetActualSpentMinutes(int? minutes, DateTimeOffset now)
    {
        ActualSpentMinutes = NormalizeEstimate(minutes);
        Touch(now);
    }

    public void SetSlaResolveBy(DateTimeOffset? resolveBy, DateTimeOffset now)
    {
        if (resolveBy is { } r && r < now.AddYears(-1))
        {
            throw new DomainException("task.sla_invalid", "SLA resolve time is too far in the past.");
        }

        SlaResolveBy = resolveBy;
        if (resolveBy is null || resolveBy > now)
        {
            SlaBreachedAt = null;
        }

        Touch(now);
    }

    public bool TryMarkSlaBreached(DateTimeOffset now)
    {
        if (Status != WorkTaskStatus.Open || ArchivedAt is not null || SlaResolveBy is not { } due || SlaBreachedAt is not null || now < due)
        {
            return false;
        }

        SlaBreachedAt = now;
        Touch(now);
        return true;
    }

    public void SetPrimaryAssignee(Guid? userId, DateTimeOffset now)
    {
        AssigneeId = userId;
        Touch(now);
    }

    public void SetPrimaryCategory(Guid? categoryId, DateTimeOffset now)
    {
        PrimaryCategoryId = categoryId;
        Touch(now);
    }

    public void AssignNumber(int number, DateTimeOffset now)
    {
        if (number <= 0)
        {
            throw new DomainException("task.number_invalid", "Task number must be positive.");
        }

        if (Number > 0)
        {
            throw new DomainException("task.number_immutable", "Task number cannot change.");
        }

        Number = number;
        Touch(now);
    }

    public void SetVisibility(WorkTaskVisibility visibility, DateTimeOffset now)
    {
        if (!Enum.IsDefined(visibility))
        {
            throw new DomainException("task.visibility_invalid", "Task visibility is not valid.");
        }

        Visibility = visibility;
        Touch(now);
    }

    public void BindWorkflow(Guid definitionId, int version, Guid statusId)
    {
        WorkflowDefinitionId = definitionId;
        WorkflowVersion = version;
        StatusId = statusId;
    }

    public void ApplyWorkflowStatus(TaskWorkflowStatus status, Guid? actorId, DateTimeOffset now)
    {
        StatusId = status.Id;
        if (status.MapsToDone)
        {
            if (Status != WorkTaskStatus.Done)
            {
                Status = WorkTaskStatus.Done;
                CompletedAt = now;
                CompletedBy = actorId;
            }
        }
        else
        {
            if (Status != WorkTaskStatus.Open)
            {
                Status = WorkTaskStatus.Open;
                CompletedAt = null;
                CompletedBy = null;
            }
        }

        Touch(now);
    }

    public void Complete(Guid userId, DateTimeOffset now)
    {
        if (Status == WorkTaskStatus.Done)
        {
            return;
        }

        Status = WorkTaskStatus.Done;
        CompletedAt = now;
        CompletedBy = userId;
        Touch(now);
    }

    public void Reopen(DateTimeOffset now)
    {
        if (Status == WorkTaskStatus.Open)
        {
            return;
        }

        Status = WorkTaskStatus.Open;
        CompletedAt = null;
        CompletedBy = null;
        Touch(now);
    }

    public void Archive(DateTimeOffset now)
    {
        if (ArchivedAt is not null)
        {
            return;
        }

        ArchivedAt = now;
        Touch(now);
    }

    public void Restore(DateTimeOffset now)
    {
        if (ArchivedAt is null)
        {
            return;
        }

        ArchivedAt = null;
        Touch(now);
    }

    /// <summary>Bumps revision when estimate shares change (C6).</summary>
    public void MarkAllocationChanged(DateTimeOffset now) => Touch(now);

    private static int? NormalizeEstimate(int? minutes)
    {
        if (minutes is null)
        {
            return null;
        }

        if (minutes is < 0 or > 10_000_000)
        {
            throw new DomainException("task.estimate_invalid", "Estimate must be between 0 and 10000000 minutes.");
        }

        return minutes;
    }

    private static byte? NormalizeProgress(byte? percent)
    {
        if (percent is null)
        {
            return null;
        }

        if (percent > 100)
        {
            throw new DomainException("task.progress_invalid", "Progress must be between 0 and 100.");
        }

        return percent;
    }

    private void SetText(string title, string? notes)
    {
        var t = (title ?? string.Empty).Trim();
        if (t.Length is 0 or > MaxTitleLength || t.Any(char.IsControl))
        {
            throw new DomainException("task.title_invalid", $"A task needs a title of 1–{MaxTitleLength} characters.");
        }

        var n = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (n is { Length: > MaxNotesLength })
        {
            throw new DomainException("task.notes_too_long", $"Notes are limited to {MaxNotesLength} characters.");
        }

        Title = t;
        Notes = n;
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Revision++;
    }
}

/// <summary>A user assigned to a task with a role (ADR-056). Soft-removed rows keep history.</summary>
public sealed class TaskAssignee : Entity, ITenantOwned
{
    private TaskAssignee() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    public Guid UserId { get; private set; }

    public string Role { get; private set; } = TaskAssigneeRoles.Responsible;

    public bool IsPrimary { get; private set; }

    public Guid AssignedBy { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public static TaskAssignee Assign(Guid taskId, Guid userId, string role, bool isPrimary, Guid assignedBy, DateTimeOffset now) => new()
    {
        TaskId = taskId,
        UserId = userId,
        Role = TaskAssigneeRoles.Normalize(role),
        IsPrimary = isPrimary,
        AssignedBy = assignedBy,
        AssignedAt = now,
    };

    public void SetPrimary(bool primary) => IsPrimary = primary;

    public void SetRole(string role) => Role = TaskAssigneeRoles.Normalize(role);

    public void Remove(DateTimeOffset now) => RemovedAt ??= now;
}

public static class TaskDependencyTypes
{
    public const string FinishToStart = "FinishToStart";
}

/// <summary>Task→page edge (ADR-058). Distinct from Content↔Content KnowledgeRelationships.</summary>
public sealed class TaskContentLink : Entity, ITenantOwned
{
    public const int MaxPerTask = 100;

    private TaskContentLink() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    public Guid ContentId { get; private set; }

    public string RelationshipType { get; private set; } = KnowledgeRelationshipTypes.RelatedTo;

    public bool IsPrimary { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static TaskContentLink Create(
        Guid taskId,
        Guid contentId,
        string relationshipType,
        bool isPrimary,
        Guid userId,
        DateTimeOffset now) => new()
    {
        TaskId = taskId,
        ContentId = contentId,
        RelationshipType = KnowledgeRelationshipTypes.Normalize(relationshipType),
        IsPrimary = isPrimary,
        CreatedBy = userId,
        CreatedAt = now,
    };

    public void SetPrimary(bool primary) => IsPrimary = primary;

    public void SetRelationshipType(string type) => RelationshipType = KnowledgeRelationshipTypes.Normalize(type);
}

/// <summary>Due-date reminder offset for a task (Stage E1).</summary>
public sealed class TaskReminder : Entity, ITenantOwned
{
    public const int MaxPerTask = 5;

    private TaskReminder() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    /// <summary>Minutes before the due date anchor (09:00 UTC on the due date).</summary>
    public int MinutesBefore { get; private set; }

    public bool InApp { get; private set; } = true;

    public bool Email { get; private set; }

    /// <summary>Due date (yyyy-MM-dd) this reminder last fired for.</summary>
    public string? LastDeliveredForDueDate { get; private set; }

    public DateTimeOffset? LastDeliveredAt { get; private set; }

    public static TaskReminder Create(Guid taskId, int minutesBefore, bool inApp, bool email)
    {
        if (minutesBefore is < 0 or > 60 * 24 * 30)
        {
            throw new DomainException("task.reminder_invalid", "Reminder offset must be between 0 and 30 days.");
        }

        if (!inApp && !email)
        {
            throw new DomainException("task.reminder_invalid", "Choose in-app and/or e-mail for the reminder.");
        }

        return new TaskReminder
        {
            TaskId = taskId,
            MinutesBefore = minutesBefore,
            InApp = inApp,
            Email = email,
        };
    }

    public void MarkDelivered(string dueDate, DateTimeOffset now)
    {
        LastDeliveredForDueDate = dueDate;
        LastDeliveredAt = now;
    }

    public void ClearDelivery() => LastDeliveredForDueDate = null;
}

/// <summary>Repeat rule for a task series (Stage E2). Instances are materialized as separate tasks.</summary>
public sealed class TaskRecurrence : Entity, ITenantOwned
{
    public const int MaxHorizonDays = 120;
    public const int MaxMaterializePerRun = 32;
    public const int MaxDueOffsetDays = 366;

    private TaskRecurrence() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    public DateOnly AnchorDate { get; private set; }

    /// <summary>Due date = occurrence + offset days.</summary>
    public int DueOffsetDays { get; private set; }

    public bool Active { get; private set; } = true;

    public RecurrenceFrequency Frequency { get; private set; }

    public int Interval { get; private set; } = 1;

    public int WeekDays { get; private set; }

    public RecurrenceCalendar Calendar { get; private set; }

    public DateOnly? Until { get; private set; }

    public int? Count { get; private set; }

    public int MonthWeek { get; private set; }

    public string? LastMaterializedOccurrence { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public RecurrenceRule Rule => new(Frequency, Interval, WeekDays, Calendar, Until, Count, MonthWeek);

    public static TaskRecurrence Create(Guid taskId, DateOnly anchor, int dueOffsetDays, RecurrenceRule rule, DateTimeOffset now)
    {
        rule = ValidateRule(anchor, dueOffsetDays, rule);
        return new TaskRecurrence
        {
            TaskId = taskId,
            AnchorDate = anchor,
            DueOffsetDays = dueOffsetDays,
            Active = true,
            Frequency = rule.Frequency,
            Interval = rule.Interval,
            WeekDays = rule.WeekDays,
            Calendar = rule.Calendar,
            Until = rule.Until,
            Count = rule.Count,
            MonthWeek = rule.MonthWeek,
            UpdatedAt = now,
        };
    }

    public void Replace(DateOnly anchor, int dueOffsetDays, RecurrenceRule rule, bool active, DateTimeOffset now)
    {
        rule = ValidateRule(anchor, dueOffsetDays, rule);
        var anchorChanged = anchor != AnchorDate;
        if (anchorChanged || Frequency != rule.Frequency || Interval != rule.Interval)
        {
            LastMaterializedOccurrence = null;
        }

        AnchorDate = anchor;
        DueOffsetDays = dueOffsetDays;
        Active = active;
        Frequency = rule.Frequency;
        Interval = rule.Interval;
        WeekDays = rule.WeekDays;
        Calendar = rule.Calendar;
        Until = rule.Until;
        Count = rule.Count;
        MonthWeek = rule.MonthWeek;
        UpdatedAt = now;
    }

    public void Deactivate(DateTimeOffset now)
    {
        Active = false;
        UpdatedAt = now;
    }

    public void MarkMaterialized(string occurrence) => LastMaterializedOccurrence = occurrence;

    private static RecurrenceRule ValidateRule(DateOnly anchor, int dueOffsetDays, RecurrenceRule rule)
    {
        rule = CalendarEvent.NormaliseRecurrence(rule, anchor);
        if (!rule.IsRecurring)
        {
            throw new DomainException("task.recurrence_invalid", "Choose how often the task repeats.");
        }

        if (dueOffsetDays is < 0 or > MaxDueOffsetDays)
        {
            throw new DomainException("task.recurrence_invalid", "Due offset is out of range.");
        }

        return rule;
    }
}
public sealed class TaskDependency : Entity, ITenantOwned
{
    private TaskDependency() { }

    public Guid TenantId { get; private set; }

    public Guid PredecessorTaskId { get; private set; }

    public Guid SuccessorTaskId { get; private set; }

    public string Type { get; private set; } = TaskDependencyTypes.FinishToStart;

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static TaskDependency Create(Guid predecessorTaskId, Guid successorTaskId, Guid userId, DateTimeOffset now) => new()
    {
        PredecessorTaskId = predecessorTaskId,
        SuccessorTaskId = successorTaskId,
        Type = TaskDependencyTypes.FinishToStart,
        CreatedBy = userId,
        CreatedAt = now,
    };
}

/// <summary>Per-assignee share of a task's original estimate (Stage C6 workload).</summary>
public sealed class TaskEstimateAllocation : Entity, ITenantOwned
{
    private TaskEstimateAllocation() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    public Guid UserId { get; private set; }

    public string RoleSnapshot { get; private set; } = TaskAssigneeRoles.Contributor;

    public int AllocatedMinutes { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public int Revision { get; private set; }

    public static TaskEstimateAllocation Create(Guid taskId, Guid userId, string roleSnapshot, int allocatedMinutes, Guid updatedBy, DateTimeOffset now) => new()
    {
        TaskId = taskId,
        UserId = userId,
        RoleSnapshot = TaskAssigneeRoles.Normalize(roleSnapshot),
        AllocatedMinutes = NormalizeMinutes(allocatedMinutes),
        UpdatedAt = now,
        UpdatedBy = updatedBy,
        Revision = 1,
    };

    public void SetAllocatedMinutes(int minutes, Guid updatedBy, DateTimeOffset now)
    {
        AllocatedMinutes = NormalizeMinutes(minutes);
        UpdatedAt = now;
        UpdatedBy = updatedBy;
        Revision++;
    }

    private static int NormalizeMinutes(int minutes)
    {
        if (minutes is < 0 or > 10_000_000)
        {
            throw new DomainException("task.allocation_invalid", "Allocation must be between 0 and 10000000 minutes.");
        }

        return minutes;
    }
}

/// <summary>Reusable task blueprint for a space (Stage E3).</summary>
public sealed class TaskTemplate : Entity, ITenantOwned
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 500;
    public const int MaxPayloadJson = 100_000;
    public const int MaxPerSpace = 100;

    private TaskTemplate() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string PayloadJson { get; private set; } = "{}";

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TaskTemplate Create(Guid spaceId, string name, string? description, string payloadJson, Guid userId, DateTimeOffset now)
    {
        name = NormalizeName(name);
        if (payloadJson.Length > MaxPayloadJson)
        {
            throw new DomainException("task.template_invalid", "Template payload is too large.");
        }

        return new TaskTemplate
        {
            SpaceId = spaceId,
            Name = name,
            Description = NormalizeDescription(description),
            PayloadJson = payloadJson,
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Update(string name, string? description, string payloadJson, DateTimeOffset now)
    {
        name = NormalizeName(name);
        if (payloadJson.Length > MaxPayloadJson)
        {
            throw new DomainException("task.template_invalid", "Template payload is too large.");
        }

        Name = name;
        Description = NormalizeDescription(description);
        PayloadJson = payloadJson;
        UpdatedAt = now;
    }

    private static string NormalizeName(string name)
    {
        var t = (name ?? string.Empty).Trim();
        if (t.Length is 0 or > MaxNameLength)
        {
            throw new DomainException("task.template_name_invalid", "Template name is required (max 200 characters).");
        }

        return t;
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var t = description.Trim();
        return t.Length > MaxDescriptionLength ? t[..MaxDescriptionLength] : t;
    }
}
