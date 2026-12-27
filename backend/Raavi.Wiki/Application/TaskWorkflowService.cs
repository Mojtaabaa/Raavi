using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskWorkflowStatusDto(Guid Id, string Key, string Name, string Category, string? Color);

public sealed record SpaceWorkflowSnapshot(
    Guid DefinitionId,
    int Version,
    Guid VersionRowId,
    Guid OpenStatusId,
    Guid DoneStatusId);

/// <summary>Lazy default workflow per space and task backfill (Stage C1).</summary>
public sealed class TaskWorkflowService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public async Task<SpaceWorkflowSnapshot> EnsureSpaceDefaultAsync(Guid spaceId, CancellationToken ct)
    {
        var def = await db.TaskWorkflowDefinitions.FirstOrDefaultAsync(d => d.SpaceId == spaceId && d.IsEnabled, ct).ConfigureAwait(false);
        if (def is not null)
        {
            return await LoadSnapshotAsync(def, ct).ConfigureAwait(false);
        }

        var now = clock.UtcNow;
        def = TaskWorkflowDefinition.CreateForSpace(spaceId, now);
        db.TaskWorkflowDefinitions.Add(def);

        var version = TaskWorkflowVersion.Publish(def.Id, 1, current.UserId, now);
        db.TaskWorkflowVersions.Add(version);

        var open = TaskWorkflowStatus.Create(version.Id, "open", "Open", TaskWorkflowStatusCategories.Active, "#6B7280", 0, false, true);
        var done = TaskWorkflowStatus.Create(version.Id, "done", "Done", TaskWorkflowStatusCategories.Terminal, "#16A34A", 1, true, false);
        db.TaskWorkflowStatuses.AddRange(open, done);

        db.TaskWorkflowTransitions.AddRange(
            TaskWorkflowTransition.Create(version.Id, open.Id, done.Id, "complete", "Complete", TaskWorkflowTransitionPermissions.Complete, 0),
            TaskWorkflowTransition.Create(version.Id, done.Id, open.Id, "reopen", "Reopen", TaskWorkflowTransitionPermissions.Complete, 1));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new SpaceWorkflowSnapshot(def.Id, 1, version.Id, open.Id, done.Id);
    }

    public async Task<SpaceWorkflowSnapshot?> TrySnapshotForSpaceDefinitionAsync(Guid spaceId, Guid definitionId, CancellationToken ct)
    {
        var def = await db.TaskWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == definitionId && d.SpaceId == spaceId && d.IsEnabled, ct).ConfigureAwait(false);
        return def is null ? null : await LoadSnapshotAsync(def, ct).ConfigureAwait(false);
    }

    public async Task EnsureTaskWorkflowAsync(WorkTask task, CancellationToken ct)
    {
        if (task.WorkflowDefinitionId is not null && task.StatusId is not null)
        {
            return;
        }

        var snap = await EnsureSpaceDefaultAsync(task.SpaceId, ct).ConfigureAwait(false);
        var statusId = task.Status == WorkTaskStatus.Done ? snap.DoneStatusId : snap.OpenStatusId;
        task.BindWorkflow(snap.DefinitionId, snap.Version, statusId);
    }

    public async Task<IReadOnlyDictionary<Guid, TaskWorkflowStatusDto>> LoadStatusDtosAsync(IReadOnlyCollection<Guid> statusIds, CancellationToken ct)
    {
        if (statusIds.Count == 0)
        {
            return new Dictionary<Guid, TaskWorkflowStatusDto>();
        }

        var rows = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => statusIds.Contains(s.Id)).ToListAsync(ct).ConfigureAwait(false);
        return rows.ToDictionary(s => s.Id, s => new TaskWorkflowStatusDto(s.Id, s.Key, s.Name, s.Category, s.Color));
    }

    public async Task<TaskWorkflowDefaultDto?> GetDefaultForSpaceAsync(string spaceKey, CancellationToken ct)
    {
        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Key == spaceKey, ct).ConfigureAwait(false);
        if (space is null)
        {
            return null;
        }

        var def = await db.TaskWorkflowDefinitions.AsNoTracking().FirstOrDefaultAsync(d => d.SpaceId == space.Id && d.IsEnabled, ct).ConfigureAwait(false);
        if (def is null)
        {
            var snap = await EnsureSpaceDefaultAsync(space.Id, ct).ConfigureAwait(false);
            def = await db.TaskWorkflowDefinitions.AsNoTracking().FirstAsync(d => d.Id == snap.DefinitionId, ct).ConfigureAwait(false);
        }

        return await BuildDefaultDtoAsync(def, ct).ConfigureAwait(false);
    }

    private async Task<SpaceWorkflowSnapshot> LoadSnapshotAsync(TaskWorkflowDefinition def, CancellationToken ct)
    {
        var version = await db.TaskWorkflowVersions.AsNoTracking()
            .Where(v => v.DefinitionId == def.Id && v.Version == def.LatestPublishedVersion)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (version is null)
        {
            throw new InvalidOperationException($"Workflow definition {def.Id} has no version row for v{def.LatestPublishedVersion}. Data may be corrupted.");
        }

        var statuses = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => s.VersionId == version.Id).ToListAsync(ct).ConfigureAwait(false);
        var open = statuses.FirstOrDefault(s => s.IsInitial)
            ?? statuses.FirstOrDefault()
            ?? throw new InvalidOperationException($"Workflow version {version.Id} has no statuses.");
        var done = statuses.FirstOrDefault(s => s.RequiresCompleteGuards && s.Category == TaskWorkflowStatusCategories.Terminal)
            ?? statuses.FirstOrDefault(s => s.Category is TaskWorkflowStatusCategories.Terminal or TaskWorkflowStatusCategories.Cancelled)
            ?? open;
        return new SpaceWorkflowSnapshot(def.Id, def.LatestPublishedVersion, version.Id, open.Id, done.Id);
    }

    public Task<TaskWorkflowDefaultDto?> GetDefaultForSpaceByDefinitionAsync(TaskWorkflowDefinition def, CancellationToken ct) =>
        BuildDefaultDtoAsync(def, ct);

    public async Task<TaskWorkflowDraftDocument?> BuildDraftFromPublishedAsync(TaskWorkflowDefinition def, CancellationToken ct)
    {
        if (def.LatestPublishedVersion < 1)
        {
            return null;
        }

        var version = await db.TaskWorkflowVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.DefinitionId == def.Id && v.Version == def.LatestPublishedVersion, ct).ConfigureAwait(false);
        if (version is null)
        {
            return null;
        }
        var statusRows = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => s.VersionId == version.Id).OrderBy(s => s.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        var keyById = statusRows.ToDictionary(s => s.Id, s => s.Key);
        var statuses = statusRows.Select(s => new TaskWorkflowDraftStatusWrite(
            s.Key, s.Name, s.Category, s.Color, s.SortOrder, s.IsInitial, s.RequiresCompleteGuards)).ToList();
        var transitions = await db.TaskWorkflowTransitions.AsNoTracking().Where(t => t.VersionId == version.Id).OrderBy(t => t.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        var transitionWrites = transitions.Select(t => new TaskWorkflowDraftTransitionWrite(
            keyById[t.FromStatusId], keyById[t.ToStatusId], t.Key, t.Name, t.RequiredPermission, t.SortOrder)).ToList();
        return new TaskWorkflowDraftDocument(statuses, transitionWrites);
    }

    private async Task<TaskWorkflowDefaultDto?> BuildDefaultDtoAsync(TaskWorkflowDefinition def, CancellationToken ct)
    {
        if (def.LatestPublishedVersion < 1)
        {
            return null;
        }

        var version = await db.TaskWorkflowVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.DefinitionId == def.Id && v.Version == def.LatestPublishedVersion, ct).ConfigureAwait(false);
        if (version is null)
        {
            return null;
        }
        var statuses = await db.TaskWorkflowStatuses.AsNoTracking().Where(s => s.VersionId == version.Id).OrderBy(s => s.SortOrder)
            .Select(s => new TaskWorkflowStatusDto(s.Id, s.Key, s.Name, s.Category, s.Color)).ToListAsync(ct).ConfigureAwait(false);
        var transitions = await db.TaskWorkflowTransitions.AsNoTracking().Where(t => t.VersionId == version.Id).OrderBy(t => t.SortOrder)
            .Select(t => new TaskWorkflowTransitionDto(t.Id, t.FromStatusId, t.ToStatusId, t.Key, t.Name, t.RequiredPermission)).ToListAsync(ct).ConfigureAwait(false);
        return new TaskWorkflowDefaultDto(def.Id, def.LatestPublishedVersion, statuses, transitions);
    }
}

public sealed record TaskWorkflowTransitionDto(Guid Id, Guid FromStatusId, Guid ToStatusId, string? Key, string Name, string RequiredPermission);

public sealed record TaskWorkflowDefaultDto(
    Guid DefinitionId,
    int Version,
    IReadOnlyList<TaskWorkflowStatusDto> Statuses,
    IReadOnlyList<TaskWorkflowTransitionDto> Transitions);
