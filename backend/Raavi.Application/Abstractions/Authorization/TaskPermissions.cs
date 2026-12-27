namespace Raavi.Application.Abstractions.Authorization;

/// <summary>Stable task permission keys (Task Management 2.0). Persisted on custom roles; never rename.</summary>
public static class TaskPermissions
{
    public const string View = "task.view";
    public const string Create = "task.create";
    public const string Edit = "task.edit";
    public const string Delete = "task.delete";
    public const string Assign = "task.assign";
    public const string Export = "task.export";
    public const string CategoryManage = "task.category.manage";
    public const string RoleManage = "task.role.manage";

    public static readonly IReadOnlyList<TaskPermissionDefinition> Catalog =
    [
        new(View, "View tasks in allowed scopes"),
        new(Create, "Create tasks"),
        new(Edit, "Edit task fields"),
        new(Delete, "Delete tasks (in addition to space Delete when scoped)"),
        new(Assign, "Change assignees"),
        new(Export, "Export task lists"),
        new(CategoryManage, "Manage category tree in assigned scope"),
        new(RoleManage, "Manage task roles and assignments"),
    ];

    public static readonly HashSet<string> AllKeys = new(Catalog.Select(c => c.Key), StringComparer.Ordinal);
}

public sealed record TaskPermissionDefinition(string Key, string Description);