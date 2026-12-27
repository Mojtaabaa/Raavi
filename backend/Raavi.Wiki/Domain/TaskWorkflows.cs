using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

public static class TaskWorkflowStatusCategories
{
    public const string Active = "Active";
    public const string Terminal = "Terminal";
    public const string Cancelled = "Cancelled";
}

public static class TaskWorkflowTransitionPermissions
{
    public const string Edit = "Edit";
    public const string Complete = "Complete";
    public const string Administer = "Administer";
}

/// <summary>Space-scoped task status workflow definition (Stage C1, ADR-057).</summary>
public sealed class TaskWorkflowDefinition : Entity, ITenantOwned
{
    public const int MaxNameLength = 120;

    private TaskWorkflowDefinition() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsEnabled { get; private set; } = true;

    public int LatestPublishedVersion { get; private set; }

    public int Revision { get; private set; } = 1;

    /// <summary>Unpublished editor graph (Stage C2); validated on publish.</summary>
    public string? DraftJson { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TaskWorkflowDefinition CreateForSpace(Guid spaceId, DateTimeOffset now)
    {
        return new TaskWorkflowDefinition
        {
            SpaceId = spaceId,
            Name = "Default",
            LatestPublishedVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void SetDraft(string? draftJson, DateTimeOffset now)
    {
        DraftJson = string.IsNullOrWhiteSpace(draftJson) ? null : draftJson.Trim();
        Touch(now);
    }

    public void MarkPublished(int version, DateTimeOffset now)
    {
        LatestPublishedVersion = version;
        Touch(now);
    }

    public void SetEnabled(bool enabled, DateTimeOffset now)
    {
        IsEnabled = enabled;
        Touch(now);
    }

    public void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Revision++;
    }
}

/// <summary>Immutable published workflow snapshot.</summary>
public sealed class TaskWorkflowVersion : Entity, ITenantOwned
{
    private TaskWorkflowVersion() { }

    public Guid TenantId { get; private set; }

    public Guid DefinitionId { get; private set; }

    public int Version { get; private set; }

    public DateTimeOffset PublishedAt { get; private set; }

    public Guid PublishedBy { get; private set; }

    public static TaskWorkflowVersion Publish(Guid definitionId, int version, Guid userId, DateTimeOffset now) => new()
    {
        DefinitionId = definitionId,
        Version = version,
        PublishedAt = now,
        PublishedBy = userId,
    };
}

/// <summary>Status node within a workflow version.</summary>
public sealed class TaskWorkflowStatus : Entity, ITenantOwned
{
    public const int MaxKeyLength = 64;
    public const int MaxNameLength = 120;
    public const int MaxColorLength = 32;

    private TaskWorkflowStatus() { }

    public Guid TenantId { get; private set; }

    public Guid VersionId { get; private set; }

    public string Key { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Category { get; private set; } = TaskWorkflowStatusCategories.Active;

    public string? Color { get; private set; }

    public int SortOrder { get; private set; }

    public bool RequiresCompleteGuards { get; private set; }

    public bool IsInitial { get; private set; }

    public static TaskWorkflowStatus Create(
        Guid versionId,
        string key,
        string name,
        string category,
        string? color,
        int sortOrder,
        bool requiresCompleteGuards,
        bool isInitial) => new()
    {
        VersionId = versionId,
        Key = NormalizeKey(key),
        Name = NormalizeName(name),
        Category = category,
        Color = color,
        SortOrder = sortOrder,
        RequiresCompleteGuards = requiresCompleteGuards,
        IsInitial = isInitial,
    };

    public bool MapsToDone => Category is TaskWorkflowStatusCategories.Terminal or TaskWorkflowStatusCategories.Cancelled;

    private static string NormalizeKey(string key)
    {
        var k = (key ?? string.Empty).Trim();
        if (k.Length is 0 or > MaxKeyLength || k.Any(char.IsControl))
        {
            throw new DomainException("task.workflow.key_invalid", "Workflow status key is not valid.");
        }

        return k;
    }

    private static string NormalizeName(string name)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > MaxNameLength)
        {
            throw new DomainException("task.workflow.name_invalid", "Workflow status name is not valid.");
        }

        return n;
    }
}

/// <summary>Directed edge between statuses in a version.</summary>
public sealed class TaskWorkflowTransition : Entity, ITenantOwned
{
    public const int MaxKeyLength = 64;
    public const int MaxNameLength = 120;

    private TaskWorkflowTransition() { }

    public Guid TenantId { get; private set; }

    public Guid VersionId { get; private set; }

    public Guid FromStatusId { get; private set; }

    public Guid ToStatusId { get; private set; }

    public string? Key { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string RequiredPermission { get; private set; } = TaskWorkflowTransitionPermissions.Complete;

    public int SortOrder { get; private set; }

    public static TaskWorkflowTransition Create(
        Guid versionId,
        Guid fromStatusId,
        Guid toStatusId,
        string? key,
        string name,
        string requiredPermission,
        int sortOrder) => new()
    {
        VersionId = versionId,
        FromStatusId = fromStatusId,
        ToStatusId = toStatusId,
        Key = string.IsNullOrWhiteSpace(key) ? null : key.Trim(),
        Name = name.Trim(),
        RequiredPermission = requiredPermission,
        SortOrder = sortOrder,
    };
}
