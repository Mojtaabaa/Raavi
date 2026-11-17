using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskWorkflowDefinitionDto(
    Guid Id,
    string SpaceKey,
    string Name,
    bool IsEnabled,
    int LatestPublishedVersion,
    int Revision,
    TaskWorkflowDraftDocument? Draft,
    TaskWorkflowDefaultDto? Published);

public sealed record TaskWorkflowVersionSummaryDto(int Version, DateTimeOffset PublishedAt, Guid PublishedBy);

public sealed record TaskWorkflowMigrateResult(int MigratedCount, int TargetVersion);

public sealed class TaskWorkflowAdminService(WikiDbContext db, SpaceService spaces, WikiAuthorizer authz, ICurrentUser current, IClock clock, TaskWorkflowService workflows)
{
    public static readonly Error NotFound = new("task.workflow.not_found", "Task workflow was not found.", ErrorKind.NotFound);

    public async Task<Result<TaskWorkflowDefinitionDto>> GetByIdAsync(Guid definitionId, CancellationToken ct)
    {
        var def = await db.TaskWorkflowDefinitions.AsNoTracking().FirstOrDefaultAsync(d => d.Id == definitionId, ct).ConfigureAwait(false);
        if (def is null)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(NotFound);
        }

        var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == def.SpaceId, ct).ConfigureAwait(false);
        var rights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(NotFound);
        }

        return Result<TaskWorkflowDefinitionDto>.Success(await ToDtoAsync(def, space.Key, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskWorkflowDefinitionDto>> GetForSpaceAsync(string spaceKey, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(WikiErrors.SpaceNotFound);
        }

        await workflows.EnsureSpaceDefaultAsync(space.Space.Id, ct).ConfigureAwait(false);
        // Prefer the enabled workflow; fall back to any workflow (disabled) so the admin panel can still show it.
        var def = await db.TaskWorkflowDefinitions.AsNoTracking()
            .Where(d => d.SpaceId == space.Space.Id)
            .OrderByDescending(d => d.IsEnabled)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (def is null)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(NotFound);
        }

        return Result<TaskWorkflowDefinitionDto>.Success(await ToDtoAsync(def, space.Space.Key, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskWorkflowDefinitionDto>> PutDraftAsync(Guid definitionId, int expectedRevision, TaskWorkflowDraftDocument draft, CancellationToken ct)
    {
        var loaded = await LoadAdminDefinitionAsync(definitionId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(loaded.Error!);
        }

        var (def, spaceKey) = loaded.Value;
        if (def.Revision != expectedRevision)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(ETags.PreconditionFailed);
        }

        var err = TaskWorkflowDraftValidator.Validate(draft);
        if (err is not null)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(err);
        }

        def.SetDraft(TaskWorkflowDraftJson.Serialize(draft), clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskWorkflowDefinitionDto>.Success(await ToDtoAsync(def, spaceKey, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskWorkflowDefaultDto>> PublishAsync(Guid definitionId, int expectedRevision, CancellationToken ct)
    {
        var loaded = await LoadAdminDefinitionAsync(definitionId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskWorkflowDefaultDto>.Failure(loaded.Error!);
        }

        var (def, _) = loaded.Value;
        if (def.Revision != expectedRevision)
        {
            return Result<TaskWorkflowDefaultDto>.Failure(ETags.PreconditionFailed);
        }

        if (string.IsNullOrWhiteSpace(def.DraftJson))
        {
            return Result<TaskWorkflowDefaultDto>.Failure(new Error("task.workflow.no_draft", "Save a draft before publishing.", ErrorKind.Validation));
        }

        TaskWorkflowDraftDocument draft;
        try
        {
            draft = TaskWorkflowDraftJson.Parse(def.DraftJson);
        }
        catch
        {
            return Result<TaskWorkflowDefaultDto>.Failure(new Error("task.workflow.draft_invalid", "Draft JSON could not be read.", ErrorKind.Validation));
        }

        var err = TaskWorkflowDraftValidator.Validate(draft);
        if (err is not null)
        {
            return Result<TaskWorkflowDefaultDto>.Failure(err);
        }

        var now = clock.UtcNow;
        var next = def.LatestPublishedVersion + 1;
        var version = TaskWorkflowVersion.Publish(def.Id, next, current.UserId, now);
        db.TaskWorkflowVersions.Add(version);

        var idByKey = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in draft.Statuses.OrderBy(s => s.SortOrder))
        {
            var row = TaskWorkflowStatus.Create(version.Id, s.Key, s.Name, s.Category, s.Color, s.SortOrder, s.RequiresCompleteGuards, s.IsInitial);
            db.TaskWorkflowStatuses.Add(row);
            idByKey[s.Key] = row.Id;
        }

        foreach (var t in draft.Transitions.OrderBy(t => t.SortOrder))
        {
            db.TaskWorkflowTransitions.Add(TaskWorkflowTransition.Create(
                version.Id, idByKey[t.FromKey], idByKey[t.ToKey], t.Key, t.Name, t.RequiredPermission, t.SortOrder));
        }

        def.MarkPublished(next, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var published = await workflows.GetDefaultForSpaceByDefinitionAsync(def, ct).ConfigureAwait(false);
        if (published is null)
        {
            return Result<TaskWorkflowDefaultDto>.Failure(new Error("task.workflow.version_missing", "Published version data could not be loaded.", ErrorKind.Conflict));
        }

        return Result<TaskWorkflowDefaultDto>.Success(published);
    }

    public async Task<Result<TaskWorkflowDefinitionDto>> SetEnabledAsync(Guid definitionId, int expectedRevision, bool enabled, CancellationToken ct)
    {
        var loaded = await LoadAdminDefinitionAsync(definitionId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(loaded.Error!);
        }

        var (def, spaceKey) = loaded.Value;
        if (def.Revision != expectedRevision)
        {
            return Result<TaskWorkflowDefinitionDto>.Failure(ETags.PreconditionFailed);
        }

        def.SetEnabled(enabled, clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskWorkflowDefinitionDto>.Success(await ToDtoAsync(def, spaceKey, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskWorkflowMigrateResult>> MigrateTasksToLatestAsync(string spaceKey, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskWorkflowMigrateResult>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanAdminister)
        {
            return Result<TaskWorkflowMigrateResult>.Failure(WikiErrors.Forbidden);
        }

        var def = await db.TaskWorkflowDefinitions.FirstOrDefaultAsync(d => d.SpaceId == space.Space.Id && d.IsEnabled, ct).ConfigureAwait(false);
        if (def is null)
        {
            return Result<TaskWorkflowMigrateResult>.Failure(NotFound);
        }

        var latest = def.LatestPublishedVersion;
        var versionRow = await db.TaskWorkflowVersions.AsNoTracking()
            .FirstAsync(v => v.DefinitionId == def.Id && v.Version == latest, ct).ConfigureAwait(false);
        var newStatuses = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => s.VersionId == versionRow.Id).ToListAsync(ct).ConfigureAwait(false);
        var newByKey = newStatuses.ToDictionary(s => s.Key, s => s, StringComparer.OrdinalIgnoreCase);

        var tasks = await db.WorkTasks.Where(t => t.SpaceId == space.Space.Id && t.ArchivedAt == null
            && t.WorkflowDefinitionId == def.Id && t.WorkflowVersion != null && t.WorkflowVersion < latest).ToListAsync(ct).ConfigureAwait(false);
        if (tasks.Count == 0)
        {
            return Result<TaskWorkflowMigrateResult>.Success(new TaskWorkflowMigrateResult(0, latest));
        }

        var oldVersionIds = tasks.Select(t => t.WorkflowVersion!.Value).Distinct().ToList();
        var oldVersions = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == def.Id && oldVersionIds.Contains(v.Version)).ToListAsync(ct).ConfigureAwait(false);
        var oldStatusMap = new Dictionary<int, Dictionary<Guid, string>>();
        foreach (var ov in oldVersions)
        {
            var rows = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => s.VersionId == ov.Id).ToListAsync(ct).ConfigureAwait(false);
            oldStatusMap[ov.Version] = rows.ToDictionary(r => r.Id, r => r.Key);
        }

        foreach (var task in tasks)
        {
            if (task.StatusId is null || task.WorkflowVersion is not { } ver)
            {
                continue;
            }

            if (!oldStatusMap.TryGetValue(ver, out var idToKey) || !idToKey.TryGetValue(task.StatusId.Value, out var key))
            {
                return Result<TaskWorkflowMigrateResult>.Failure(new Error("task.workflow.migrate_unknown_status", "A task is bound to an unknown status.", ErrorKind.Conflict));
            }

            if (!newByKey.TryGetValue(key, out var mapped))
            {
                return Result<TaskWorkflowMigrateResult>.Failure(new Error("task.workflow.migrate_missing_key", $"Published version v{latest} has no status “{key}”.", ErrorKind.Validation));
            }

            task.BindWorkflow(def.Id, latest, mapped.Id);
            task.ApplyWorkflowStatus(mapped, mapped.MapsToDone ? current.UserId : null, clock.UtcNow);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskWorkflowMigrateResult>.Success(new TaskWorkflowMigrateResult(tasks.Count, latest));
    }

    public async Task<Result<IReadOnlyList<TaskWorkflowVersionSummaryDto>>> ListVersionsAsync(Guid definitionId, CancellationToken ct)
    {
        var view = await ResolveViewDefinitionAsync(definitionId, ct).ConfigureAwait(false);
        if (!view.IsSuccess)
        {
            return Result<IReadOnlyList<TaskWorkflowVersionSummaryDto>>.Failure(view.Error!);
        }

        var rows = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == definitionId)
            .OrderByDescending(v => v.Version)
            .Select(v => new TaskWorkflowVersionSummaryDto(v.Version, v.PublishedAt, v.PublishedBy))
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskWorkflowVersionSummaryDto>>.Success(rows);
    }

    public async Task<Result<TaskWorkflowDefaultDto>> GetVersionAsync(Guid definitionId, int version, CancellationToken ct)
    {
        var space = await ResolveViewDefinitionAsync(definitionId, ct).ConfigureAwait(false);
        if (!space.IsSuccess)
        {
            return Result<TaskWorkflowDefaultDto>.Failure(space.Error!);
        }

        return await LoadVersionSnapshotAsync(definitionId, version, ct).ConfigureAwait(false);
    }

    private async Task<Result<TaskWorkflowDefaultDto>> LoadVersionSnapshotAsync(Guid definitionId, int version, CancellationToken ct)
    {
        var versionRow = await db.TaskWorkflowVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.DefinitionId == definitionId && v.Version == version, ct).ConfigureAwait(false);
        if (versionRow is null)
        {
            return Result<TaskWorkflowDefaultDto>.Failure(NotFound);
        }

        var statuses = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => s.VersionId == versionRow.Id).OrderBy(s => s.SortOrder)
            .Select(s => new TaskWorkflowStatusDto(s.Id, s.Key, s.Name, s.Category, s.Color)).ToListAsync(ct).ConfigureAwait(false);
        var transitions = await db.TaskWorkflowTransitions.AsNoTracking().Where(t => t.VersionId == versionRow.Id).OrderBy(t => t.SortOrder)
            .Select(t => new TaskWorkflowTransitionDto(t.Id, t.FromStatusId, t.ToStatusId, t.Key, t.Name, t.RequiredPermission)).ToListAsync(ct).ConfigureAwait(false);
        return Result<TaskWorkflowDefaultDto>.Success(new TaskWorkflowDefaultDto(definitionId, version, statuses, transitions));
    }

    private async Task<Result<(TaskWorkflowDefinition Def, string SpaceKey)>> LoadAdminDefinitionAsync(Guid definitionId, bool track, CancellationToken ct)
    {
        var def = await (track ? db.TaskWorkflowDefinitions : db.TaskWorkflowDefinitions.AsNoTracking())
            .FirstOrDefaultAsync(d => d.Id == definitionId, ct).ConfigureAwait(false);
        if (def is null)
        {
            return Result<(TaskWorkflowDefinition, string)>.Failure(NotFound);
        }

        var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == def.SpaceId, ct).ConfigureAwait(false);
        var rights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        if (!rights.CanAdminister)
        {
            return Result<(TaskWorkflowDefinition, string)>.Failure(WikiErrors.Forbidden);
        }

        return Result<(TaskWorkflowDefinition, string)>.Success((def, space.Key));
    }

    private async Task<Result> ResolveViewDefinitionAsync(Guid definitionId, CancellationToken ct)
    {
        var def = await db.TaskWorkflowDefinitions.AsNoTracking().FirstOrDefaultAsync(d => d.Id == definitionId, ct).ConfigureAwait(false);
        if (def is null)
        {
            return Result.Failure(NotFound);
        }

        var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == def.SpaceId, ct).ConfigureAwait(false);
        var rights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        return rights.CanView ? Result.Success() : Result.Failure(NotFound);
    }

    private async Task<TaskWorkflowDefinitionDto> ToDtoAsync(TaskWorkflowDefinition def, string spaceKey, CancellationToken ct)
    {
        TaskWorkflowDraftDocument? draft = null;
        if (!string.IsNullOrWhiteSpace(def.DraftJson))
        {
            try
            {
                draft = TaskWorkflowDraftJson.Parse(def.DraftJson);
            }
            catch
            {
                draft = null;
            }
        }

        if (draft is null)
        {
            draft = await workflows.BuildDraftFromPublishedAsync(def, ct).ConfigureAwait(false);
        }

        var published = await workflows.GetDefaultForSpaceByDefinitionAsync(def, ct).ConfigureAwait(false);
        return new TaskWorkflowDefinitionDto(def.Id, spaceKey, def.Name, def.IsEnabled, def.LatestPublishedVersion, def.Revision, draft, published);
    }
}