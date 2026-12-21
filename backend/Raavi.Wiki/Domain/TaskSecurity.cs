using Raavi.Application.Abstractions.Authorization;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

public enum TaskRoleScope
{
    Tenant = 1,
    CategorySubtree = 2,
}

public enum TaskRoleKind
{
    Builtin = 1,
    Custom = 2,
}

/// <summary>Built-in role templates (permissions are code-defined).</summary>
public static class TaskBuiltinRoles
{
    public const string CategoryManager = "category_manager";
    public const string TaskOperator = "task_operator";

    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> PermissionSets =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [CategoryManager] = new HashSet<string>(StringComparer.Ordinal)
            {
                TaskPermissions.View,
                TaskPermissions.Create,
                TaskPermissions.Edit,
                TaskPermissions.Delete,
                TaskPermissions.Assign,
                TaskPermissions.Export,
                TaskPermissions.CategoryManage,
            },
            [TaskOperator] = new HashSet<string>(StringComparer.Ordinal)
            {
                TaskPermissions.View,
                TaskPermissions.Create,
                TaskPermissions.Edit,
                TaskPermissions.Assign,
            },
        };

    public static readonly IReadOnlyList<TaskBuiltinRoleDefinition> Catalog =
    [
        new(CategoryManager, "Category manager", "Manage categories and tasks within an assigned subtree"),
        new(TaskOperator, "Task operator", "Create and edit tasks within assigned scope"),
    ];
}

public sealed record TaskBuiltinRoleDefinition(string Key, string Name, string Description);

public sealed class TaskCustomRole : Entity, ITenantOwned
{
    public const int MaxNameLength = 120;
    public const int MaxDescriptionLength = 500;

    private TaskCustomRole() { }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    /// <summary>Sorted comma-separated <see cref="TaskPermissions"/> keys.</summary>
    public string PermissionsCsv { get; private set; } = string.Empty;

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; } = 1;

    public static TaskCustomRole Create(string name, string? description, IEnumerable<string> permissions, Guid userId, DateTimeOffset now)
    {
        var role = new TaskCustomRole
        {
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        role.SetName(name);
        role.SetDescription(description);
        role.SetPermissions(permissions);
        return role;
    }

    public void SetName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > MaxNameLength)
        {
            throw new DomainException("task.role.name_invalid", "Role name is required and must be at most 120 characters.");
        }

        Name = trimmed;
    }

    public void SetDescription(string? description)
    {
        var trimmed = description?.Trim();
        if (trimmed?.Length > MaxDescriptionLength)
        {
            throw new DomainException("task.role.description_invalid", "Role description is too long.");
        }

        Description = string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    public void SetPermissions(IEnumerable<string> permissions)
    {
        var set = NormalizePermissions(permissions);
        PermissionsCsv = string.Join(',', set);
    }

    public IReadOnlySet<string> Permissions => ParsePermissions(PermissionsCsv);

    public void ApplyUpdate(string name, string? description, IEnumerable<string> permissions, DateTimeOffset now)
    {
        SetName(name);
        SetDescription(description);
        SetPermissions(permissions);
        UpdatedAt = now;
        Revision++;
    }

    public static IReadOnlySet<string> NormalizePermissions(IEnumerable<string> permissions)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var key in permissions ?? [])
        {
            var k = (key ?? string.Empty).Trim();
            if (k.Length == 0)
            {
                continue;
            }

            if (!TaskPermissions.AllKeys.Contains(k))
            {
                throw new DomainException("task.permission_unknown", $"Task permission '{k}' is not valid.");
            }

            set.Add(k);
        }

        if (set.Count == 0)
        {
            throw new DomainException("task.role.permissions_required", "At least one permission is required.");
        }

        return set;
    }

    public static IReadOnlySet<string> ParsePermissions(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
    }
}

public sealed class TaskPrincipalRoleAssignment : Entity, ITenantOwned
{
    private TaskPrincipalRoleAssignment() { }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public TaskRoleKind RoleKind { get; private set; }

    public string? BuiltinRoleKey { get; private set; }

    public Guid? CustomRoleId { get; private set; }

    public TaskRoleScope Scope { get; private set; }

    public Guid? CategoryId { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static TaskPrincipalRoleAssignment ForBuiltin(Guid userId, string builtinKey, TaskRoleScope scope, Guid? categoryId, Guid actorId, DateTimeOffset now) =>
        Create(userId, TaskRoleKind.Builtin, builtinKey, null, scope, categoryId, actorId, now);

    public static TaskPrincipalRoleAssignment ForCustom(Guid userId, Guid customRoleId, TaskRoleScope scope, Guid? categoryId, Guid actorId, DateTimeOffset now) =>
        Create(userId, TaskRoleKind.Custom, null, customRoleId, scope, categoryId, actorId, now);

    private static TaskPrincipalRoleAssignment Create(
        Guid userId,
        TaskRoleKind kind,
        string? builtinKey,
        Guid? customRoleId,
        TaskRoleScope scope,
        Guid? categoryId,
        Guid actorId,
        DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("task.assignment.user_invalid", "User is required.");
        }

        if (kind == TaskRoleKind.Builtin)
        {
            if (string.IsNullOrWhiteSpace(builtinKey) || !TaskBuiltinRoles.PermissionSets.ContainsKey(builtinKey.Trim()))
            {
                throw new DomainException("task.assignment.role_invalid", "Built-in task role is not valid.");
            }

            builtinKey = builtinKey.Trim();
            customRoleId = null;
        }
        else
        {
            if (customRoleId is not { } cid || cid == Guid.Empty)
            {
                throw new DomainException("task.assignment.role_invalid", "Custom task role is required.");
            }

            builtinKey = null;
        }

        if (scope == TaskRoleScope.CategorySubtree)
        {
            if (categoryId is not { } c || c == Guid.Empty)
            {
                throw new DomainException("task.assignment.scope_invalid", "Category is required for subtree scope.");
            }
        }
        else
        {
            categoryId = null;
        }

        return new TaskPrincipalRoleAssignment
        {
            UserId = userId,
            RoleKind = kind,
            BuiltinRoleKey = builtinKey,
            CustomRoleId = customRoleId,
            Scope = scope,
            CategoryId = categoryId,
            CreatedBy = actorId,
            CreatedAt = now,
        };
    }
}