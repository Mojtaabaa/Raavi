using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>Task-category scope for <see cref="IPermissionEvaluator"/> (breaks WikiAuthorizer ↔ TaskPermissionService construction cycle).</summary>
public interface ITaskCategoryAuthorization
{
    ValueTask<AuthorizationDecision> AuthorizeAsync(Guid categoryId, PermissionAction action, CancellationToken cancellationToken = default);
}

public sealed class TaskCategoryAuthorization(TaskPermissionService taskPermissions, WikiDbContext db) : ITaskCategoryAuthorization
{
    public async ValueTask<AuthorizationDecision> AuthorizeAsync(Guid categoryId, PermissionAction action, CancellationToken cancellationToken = default)
    {
        var exists = await db.TaskCategories.AsNoTracking().AnyAsync(c => c.Id == categoryId, cancellationToken).ConfigureAwait(false);
        if (!exists)
        {
            return AuthorizationDecision.Deny("not_found");
        }

        return action switch
        {
            PermissionAction.ManageTaskCategories => await taskPermissions.CanManageCategoryAsync(categoryId, cancellationToken).ConfigureAwait(false)
                ? AuthorizationDecision.Allow()
                : AuthorizationDecision.Deny("forbidden"),
            PermissionAction.View => await taskPermissions.HasAsync(TaskPermissions.View, categoryId, cancellationToken).ConfigureAwait(false)
                ? AuthorizationDecision.Allow()
                : AuthorizationDecision.Deny("forbidden"),
            PermissionAction.Edit => await taskPermissions.HasAsync(TaskPermissions.Edit, categoryId, cancellationToken).ConfigureAwait(false)
                ? AuthorizationDecision.Allow()
                : AuthorizationDecision.Deny("forbidden"),
            PermissionAction.Delete => await taskPermissions.HasAsync(TaskPermissions.Delete, categoryId, cancellationToken).ConfigureAwait(false)
                ? AuthorizationDecision.Allow()
                : AuthorizationDecision.Deny("forbidden"),
            PermissionAction.Create => await taskPermissions.HasAsync(TaskPermissions.Create, categoryId, cancellationToken).ConfigureAwait(false)
                ? AuthorizationDecision.Allow()
                : AuthorizationDecision.Deny("forbidden"),
            _ => AuthorizationDecision.Deny("forbidden"),
        };
    }
}