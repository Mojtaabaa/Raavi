using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Tenant-wide organizational category for task routing (Task Management 2.0).</summary>
public sealed class TaskCategory : Entity, ITenantOwned
{
    public const int MaxNameLength = 200;
    public const int MaxCodeLength = 64;
    public const int MaxDescriptionLength = 2000;
    public const int MaxDepth = 10;

    private TaskCategory() { }

    public Guid TenantId { get; private set; }

    public Guid? ParentCategoryId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Code { get; private set; }

    public string? Description { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public bool IsArchived { get; private set; }

    public bool AllowTaskCreation { get; private set; } = true;

    public Guid? DefaultAssigneeUserId { get; private set; }

    public Guid? DefaultWorkflowDefinitionId { get; private set; }

    public WorkTaskPriority? DefaultPriority { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; } = 1;

    public static TaskCategory CreateRoot(
        string name,
        string? code,
        string? description,
        Guid userId,
        DateTimeOffset now,
        int sortOrder = 0)
    {
        var c = new TaskCategory
        {
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
            SortOrder = sortOrder,
        };
        c.SetName(name);
        c.SetCode(code);
        c.SetDescription(description);
        return c;
    }

    public static TaskCategory CreateChild(
        Guid parentCategoryId,
        string name,
        string? code,
        string? description,
        Guid userId,
        DateTimeOffset now,
        int sortOrder = 0)
    {
        var c = CreateRoot(name, code, description, userId, now, sortOrder);
        c.ParentCategoryId = parentCategoryId;
        return c;
    }

    public void Update(
        string name,
        string? code,
        string? description,
        bool? isActive,
        bool? allowTaskCreation,
        Guid? defaultAssigneeUserId,
        bool setDefaultAssignee,
        Guid? defaultWorkflowDefinitionId,
        bool setDefaultWorkflow,
        WorkTaskPriority? defaultPriority,
        bool setDefaultPriority,
        int? sortOrder,
        Guid userId,
        DateTimeOffset now)
    {
        SetName(name);
        SetCode(code);
        SetDescription(description);
        if (isActive is { } active)
        {
            IsActive = active;
        }

        if (allowTaskCreation is { } allow)
        {
            AllowTaskCreation = allow;
        }

        if (setDefaultAssignee)
        {
            DefaultAssigneeUserId = defaultAssigneeUserId;
        }

        if (setDefaultWorkflow)
        {
            DefaultWorkflowDefinitionId = defaultWorkflowDefinitionId;
        }

        if (setDefaultPriority)
        {
            DefaultPriority = defaultPriority;
        }

        if (sortOrder is { } order)
        {
            SortOrder = order;
        }

        UpdatedBy = userId;
        UpdatedAt = now;
        Revision++;
    }

    public void Archive(Guid userId, DateTimeOffset now)
    {
        IsArchived = true;
        IsActive = false;
        AllowTaskCreation = false;
        UpdatedBy = userId;
        UpdatedAt = now;
        Revision++;
    }

    public void MoveTo(Guid? newParentId, Guid userId, DateTimeOffset now)
    {
        if (newParentId == Id)
        {
            throw new DomainException("task_category.parent_invalid", "A category cannot be its own parent.");
        }

        ParentCategoryId = newParentId;
        UpdatedBy = userId;
        UpdatedAt = now;
        Revision++;
    }

    public void SetSortOrder(int sortOrder, Guid userId, DateTimeOffset now)
    {
        if (SortOrder == sortOrder)
        {
            return;
        }

        SortOrder = sortOrder;
        UpdatedBy = userId;
        UpdatedAt = now;
        Revision++;
    }

    public static string NormalizeNameKey(string name) =>
        name.Trim().ToUpperInvariant();

    private void SetName(string name)
    {
        var n = name?.Trim() ?? string.Empty;
        if (n.Length == 0 || n.Length > MaxNameLength)
        {
            throw new DomainException("task_category.name_invalid", "Category name is required and must be within length limits.");
        }

        Name = n;
    }

    private void SetCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            Code = null;
            return;
        }

        var c = code.Trim();
        if (c.Length > MaxCodeLength)
        {
            throw new DomainException("task_category.code_invalid", "Category code is too long.");
        }

        Code = c;
    }

    private void SetDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            Description = null;
            return;
        }

        var d = description.Trim();
        if (d.Length > MaxDescriptionLength)
        {
            throw new DomainException("task_category.description_invalid", "Category description is too long.");
        }

        Description = d;
    }
}