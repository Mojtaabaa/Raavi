using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application.AgentOperations;

internal static class TaskAgentOperationAuthorization
{
    public static async Task<Result<SpaceRights>> RequireCreateAsync(
        SpaceService spaces,
        TaskPermissionService permissions,
        string spaceKey,
        Guid? primaryCategoryId,
        CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<SpaceRights>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!await permissions.CanCreateInSpaceAsync(space, primaryCategoryId, ct).ConfigureAwait(false))
        {
            return Result<SpaceRights>.Failure(WikiErrors.Forbidden);
        }

        return Result<SpaceRights>.Success(space);
    }

    public static async Task<Result<(WorkTask Task, SpaceRights Space)>> RequireEditAsync(
        TaskService tasks,
        TaskPermissionService permissions,
        Guid taskId,
        CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<(WorkTask, SpaceRights)>.Failure(loaded.Error!);
        }

        return loaded;
    }
}