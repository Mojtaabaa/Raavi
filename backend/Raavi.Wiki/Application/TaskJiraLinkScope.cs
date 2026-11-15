using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed class TaskJiraLinkScope(WikiDbContext db, WikiAuthorizer authz) : ITaskJiraLinkScope
{
    public static readonly Error NotFound = new("task.not_found", "Task not found.", ErrorKind.NotFound);
    public static readonly Error Forbidden = new("jira_link.forbidden", "You are not allowed to change links on this task.", ErrorKind.Forbidden);

    public async Task<Result<TaskJiraLinkTarget>> ResolveAsync(Guid taskId, bool requireEdit, CancellationToken ct)
    {
        var task = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct).ConfigureAwait(false);
        if (task is null || task.ArchivedAt is not null)
        {
            return Result<TaskJiraLinkTarget>.Failure(NotFound);
        }

        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == task.SpaceId, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskJiraLinkTarget>.Failure(NotFound);
        }

        var rights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<TaskJiraLinkTarget>.Failure(NotFound);
        }

        if (requireEdit && !rights.CanWrite(Raavi.Application.Abstractions.Authorization.PermissionAction.Edit))
        {
            return Result<TaskJiraLinkTarget>.Failure(Forbidden);
        }

        return Result<TaskJiraLinkTarget>.Success(new TaskJiraLinkTarget(task.Id, space.Id, space.Key, task.Title));
    }
}