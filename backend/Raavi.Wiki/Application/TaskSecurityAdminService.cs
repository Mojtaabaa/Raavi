using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskCustomRoleDto(Guid Id, string Name, string? Description, IReadOnlyList<string> Permissions, int Revision);

public sealed record TaskCustomRoleWriteRequest(string Name, string? Description, IReadOnlyList<string> Permissions);

public sealed record TaskRoleAssignmentDto(
    Guid Id,
    Guid UserId,
    string RoleKind,
    string? BuiltinRoleKey,
    Guid? CustomRoleId,
    string Scope,
    Guid? CategoryId,
    DateTimeOffset CreatedAt);

public sealed record TaskRoleAssignmentWriteRequest(
    Guid UserId,
    string RoleKind,
    string? BuiltinRoleKey,
    Guid? CustomRoleId,
    string Scope,
    Guid? CategoryId);

public sealed record TaskSecurityCatalogDto(
    IReadOnlyList<TaskPermissionDefinition> Permissions,
    IReadOnlyList<TaskBuiltinRoleDefinition> BuiltinRoles);

public sealed class TaskSecurityAdminService(
    WikiDbContext db,
    TaskPermissionService taskPermissions,
    IPrincipalDirectory directory,
    ICurrentUser current,
    IClock clock)
{
    public static readonly Error Forbidden = new("task.security.forbidden", "You cannot manage task security settings.", ErrorKind.Forbidden);
    public static readonly Error NotFound = new("task.role.not_found", "Task role was not found.", ErrorKind.NotFound);
    public static readonly Error AssignmentNotFound = new("task.assignment.not_found", "Task role assignment was not found.", ErrorKind.NotFound);
    public static readonly Error NameConflict = new("task.role.name_conflict", "A role with this name already exists.", ErrorKind.Conflict);

    public static TaskSecurityCatalogDto GetCatalog() =>
        new(TaskPermissions.Catalog, TaskBuiltinRoles.Catalog);

    public async Task<Result<IReadOnlyList<TaskCustomRoleDto>>> ListCustomRolesAsync(CancellationToken ct)
    {
        if (!await CanReadSecurityAsync(ct).ConfigureAwait(false))
        {
            return Result<IReadOnlyList<TaskCustomRoleDto>>.Failure(Forbidden);
        }

        var rows = await db.TaskCustomRoles.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskCustomRoleDto>>.Success(rows.Select(ToDto).ToList());
    }

    public async Task<Result<TaskCustomRoleDto>> CreateCustomRoleAsync(TaskCustomRoleWriteRequest request, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageRolesAsync(ct).ConfigureAwait(false))
        {
            return Result<TaskCustomRoleDto>.Failure(Forbidden);
        }

        try
        {
            var role = TaskCustomRole.Create(request.Name, request.Description, request.Permissions ?? [], current.UserId, clock.UtcNow);
            if (!await NameAvailableAsync(role.Name, null, ct).ConfigureAwait(false))
            {
                return Result<TaskCustomRoleDto>.Failure(NameConflict);
            }

            db.TaskCustomRoles.Add(role);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskCustomRoleDto>.Success(ToDto(role));
        }
        catch (DomainException ex)
        {
            return Result<TaskCustomRoleDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }

    public async Task<Result<TaskCustomRoleDto>> UpdateCustomRoleAsync(Guid id, TaskCustomRoleWriteRequest request, int expectedRevision, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageRolesAsync(ct).ConfigureAwait(false))
        {
            return Result<TaskCustomRoleDto>.Failure(Forbidden);
        }

        var role = await db.TaskCustomRoles.FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
        if (role is null)
        {
            return Result<TaskCustomRoleDto>.Failure(NotFound);
        }

        if (role.Revision != expectedRevision)
        {
            return Result<TaskCustomRoleDto>.Failure(ETags.PreconditionFailed);
        }

        try
        {
            if (!await NameAvailableAsync(request.Name, id, ct).ConfigureAwait(false))
            {
                return Result<TaskCustomRoleDto>.Failure(NameConflict);
            }

            role.ApplyUpdate(request.Name, request.Description, request.Permissions ?? [], clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskCustomRoleDto>.Success(ToDto(role));
        }
        catch (DomainException ex)
        {
            return Result<TaskCustomRoleDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }

    public async Task<Result> DeleteCustomRoleAsync(Guid id, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageRolesAsync(ct).ConfigureAwait(false))
        {
            return Result.Failure(Forbidden);
        }

        var role = await db.TaskCustomRoles.FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
        if (role is null)
        {
            return Result.Failure(NotFound);
        }

        if (await db.TaskPrincipalRoleAssignments.AnyAsync(a => a.CustomRoleId == id, ct).ConfigureAwait(false))
        {
            return Result.Failure(new Error("task.role.in_use", "Remove assignments before deleting this role.", ErrorKind.Conflict));
        }

        db.TaskCustomRoles.Remove(role);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<TaskRoleAssignmentDto>>> ListAssignmentsAsync(CancellationToken ct)
    {
        if (!await CanReadSecurityAsync(ct).ConfigureAwait(false))
        {
            return Result<IReadOnlyList<TaskRoleAssignmentDto>>.Failure(Forbidden);
        }

        var rows = await db.TaskPrincipalRoleAssignments.AsNoTracking().OrderByDescending(a => a.CreatedAt).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskRoleAssignmentDto>>.Success(rows.Select(ToAssignmentDto).ToList());
    }

    public async Task<Result<TaskRoleAssignmentDto>> AssignAsync(TaskRoleAssignmentWriteRequest request, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageRolesAsync(ct).ConfigureAwait(false))
        {
            return Result<TaskRoleAssignmentDto>.Failure(Forbidden);
        }

        if (!(await directory.GetPrincipalAsync(request.UserId, fresh: true, ct).ConfigureAwait(false)).IsActiveMember)
        {
            return Result<TaskRoleAssignmentDto>.Failure(new Error("task.assignment.user_invalid", "The user is not an active member.", ErrorKind.Validation));
        }

        if (!Enum.TryParse<TaskRoleScope>(request.Scope, true, out var scope))
        {
            return Result<TaskRoleAssignmentDto>.Failure(new Error("task.assignment.scope_invalid", "Scope is not valid.", ErrorKind.Validation));
        }

        if (!Enum.TryParse<TaskRoleKind>(request.RoleKind, true, out var kind))
        {
            return Result<TaskRoleAssignmentDto>.Failure(new Error("task.assignment.role_invalid", "Role kind is not valid.", ErrorKind.Validation));
        }

        if (scope == TaskRoleScope.CategorySubtree && request.CategoryId is { } cid
            && !await db.TaskCategories.AsNoTracking().AnyAsync(c => c.Id == cid && !c.IsArchived, ct).ConfigureAwait(false))
        {
            return Result<TaskRoleAssignmentDto>.Failure(new Error("task.category.not_found", "Category was not found.", ErrorKind.NotFound));
        }

        if (kind == TaskRoleKind.Custom && request.CustomRoleId is { } rid
            && !await db.TaskCustomRoles.AsNoTracking().AnyAsync(r => r.Id == rid, ct).ConfigureAwait(false))
        {
            return Result<TaskRoleAssignmentDto>.Failure(NotFound);
        }

        try
        {
            var assignment = kind switch
            {
                TaskRoleKind.Builtin => TaskPrincipalRoleAssignment.ForBuiltin(
                    request.UserId, request.BuiltinRoleKey ?? string.Empty, scope, request.CategoryId, current.UserId, clock.UtcNow),
                TaskRoleKind.Custom => TaskPrincipalRoleAssignment.ForCustom(
                    request.UserId, request.CustomRoleId ?? Guid.Empty, scope, request.CategoryId, current.UserId, clock.UtcNow),
                _ => throw new DomainException("task.assignment.role_invalid", "Role kind is not valid."),
            };
            db.TaskPrincipalRoleAssignments.Add(assignment);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskRoleAssignmentDto>.Success(ToAssignmentDto(assignment));
        }
        catch (DomainException ex)
        {
            return Result<TaskRoleAssignmentDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }

    public async Task<Result> UnassignAsync(Guid assignmentId, CancellationToken ct)
    {
        if (!await taskPermissions.CanManageRolesAsync(ct).ConfigureAwait(false))
        {
            return Result.Failure(Forbidden);
        }

        var row = await db.TaskPrincipalRoleAssignments.FirstOrDefaultAsync(a => a.Id == assignmentId, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Failure(AssignmentNotFound);
        }

        db.TaskPrincipalRoleAssignments.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<bool> CanReadSecurityAsync(CancellationToken ct) =>
        await taskPermissions.CanManageRolesAsync(ct).ConfigureAwait(false)
        || await taskPermissions.CanManageCategoriesAtTenantAsync(ct).ConfigureAwait(false);

    private async Task<bool> NameAvailableAsync(string name, Guid? excludeId, CancellationToken ct)
    {
        var key = name.Trim().ToUpperInvariant();
        var siblings = await db.TaskCustomRoles.AsNoTracking().Select(r => new { r.Id, r.Name }).ToListAsync(ct).ConfigureAwait(false);
        return !siblings.Any(s => s.Id != excludeId && string.Equals(s.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static TaskCustomRoleDto ToDto(TaskCustomRole role) =>
        new(role.Id, role.Name, role.Description, role.Permissions.OrderBy(p => p, StringComparer.Ordinal).ToList(), role.Revision);

    private static TaskRoleAssignmentDto ToAssignmentDto(TaskPrincipalRoleAssignment a) =>
        new(a.Id, a.UserId, a.RoleKind.ToString(), a.BuiltinRoleKey, a.CustomRoleId, a.Scope.ToString(), a.CategoryId, a.CreatedAt);
}