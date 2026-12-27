using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskContentLinkDto(
    Guid Id,
    Guid ContentId,
    string Title,
    string SpaceKey,
    string Slug,
    string RelationshipType,
    bool IsPrimary,
    DateTimeOffset CreatedAt,
    bool CanEdit);

public sealed record TaskContentLinkRequest(Guid ContentId, string? RelationshipType);

public sealed class TaskContentLinkService(
    WikiDbContext db,
    TaskService tasks,
    PageService pages,
    WikiAuthorizer authz,
    ICurrentUser current,
    IClock clock)
{
    public static readonly Error NotFound = new("task.content_link_not_found", "Page link not found.", ErrorKind.NotFound);
    public static readonly Error ContentInvalid = TaskService.ContentInvalid;
    public static readonly Error Duplicate = new("task.content_link_duplicate", "That page is already linked.", ErrorKind.Conflict);
    public static readonly Error Cap = new("task.content_link_cap", "Too many linked pages.", ErrorKind.Validation);
    public static readonly Error TargetNotViewable = new("task.content_link_target", "The page cannot be viewed.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskContentLinkDto>>> ListAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskContentLinkDto>>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        var rows = await db.TaskContentLinks.AsNoTracking()
            .Where(l => l.TaskId == taskId)
            .OrderByDescending(l => l.IsPrimary)
            .ThenByDescending(l => l.CreatedAt)
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskContentLinkDto>>.Success(await ToDtosAsync(rows, space, ct).ConfigureAwait(false));
    }

    public async Task<Result<TaskContentLinkDto>> AddAsync(Guid taskId, TaskContentLinkRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskContentLinkDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (!await db.Nodes.AnyAsync(n => n.Id == body.ContentId && n.SpaceId == task.SpaceId && n.Status != ContentStatus.Trashed, ct).ConfigureAwait(false))
        {
            return Result<TaskContentLinkDto>.Failure(ContentInvalid);
        }

        var target = await pages.LoadAsync(body.ContentId, track: false, ct).ConfigureAwait(false);
        if (!target.IsSuccess || !target.Value.Rights.CanView)
        {
            return Result<TaskContentLinkDto>.Failure(target.IsSuccess ? TargetNotViewable : target.Error!);
        }

        var count = await db.TaskContentLinks.CountAsync(l => l.TaskId == taskId, ct).ConfigureAwait(false);
        if (count >= TaskContentLink.MaxPerTask)
        {
            return Result<TaskContentLinkDto>.Failure(Cap);
        }

        if (await db.TaskContentLinks.AnyAsync(l => l.TaskId == taskId && l.ContentId == body.ContentId, ct).ConfigureAwait(false))
        {
            return Result<TaskContentLinkDto>.Failure(Duplicate);
        }

        var now = clock.UtcNow;
        var link = TaskContentLink.Create(taskId, body.ContentId, body.RelationshipType ?? KnowledgeRelationshipTypes.RelatedTo, isPrimary: false, current.UserId, now);
        db.TaskContentLinks.Add(link);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var dtos = await ToDtosAsync([link], space, ct).ConfigureAwait(false);
        return Result<TaskContentLinkDto>.Success(dtos[0]);
    }

    public async Task<Result<TaskDto>> MakePrimaryAsync(Guid taskId, Guid linkId, int expectedRevision, CancellationToken ct)
    {
        var gate = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!gate.IsSuccess)
        {
            return Result<TaskDto>.Failure(gate.Error!);
        }

        var task = await db.WorkTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct).ConfigureAwait(false);
        if (task is null)
        {
            return Result<TaskDto>.Failure(TaskService.NotFound);
        }

        if (task.Revision != expectedRevision)
        {
            return Result<TaskDto>.Failure(ETags.PreconditionFailed);
        }

        var allLinks = await db.TaskContentLinks.Where(l => l.TaskId == taskId).ToListAsync(ct).ConfigureAwait(false);
        var link = allLinks.FirstOrDefault(l => l.Id == linkId);
        if (link is null)
        {
            return Result<TaskDto>.Failure(NotFound);
        }

        var target = await pages.LoadAsync(link.ContentId, track: false, ct).ConfigureAwait(false);
        if (!target.IsSuccess || !target.Value.Rights.CanView)
        {
            return Result<TaskDto>.Failure(target.IsSuccess ? TargetNotViewable : WikiErrors.ContentNotFound);
        }

        foreach (var row in allLinks)
        {
            row.SetPrimary(false);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        link.SetPrimary(true);

        task.Update(
            link.ContentId,
            task.Title,
            task.Notes,
            task.AssigneeId,
            task.DueDate,
            clock.UtcNow,
            task.Priority,
            task.StartDate,
            setStartDate: false,
            task.ParentTaskId,
            setParent: false,
            task.OriginalEstimateMinutes,
            setOriginalEstimate: false,
            task.RemainingEstimateMinutes,
            setRemainingEstimate: false,
            task.ProgressPercent,
            setProgress: false,
            task.BlockCompleteWhenOpenChildren,
            task.BlockCompleteWhenMandatoryIncomplete);

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await tasks.GetAsync(taskId, ct).ConfigureAwait(false);
    }

    public async Task<Result> RemoveAsync(Guid linkId, CancellationToken ct)
    {
        var link = await db.TaskContentLinks.FirstOrDefaultAsync(l => l.Id == linkId, ct).ConfigureAwait(false);
        if (link is null)
        {
            return Result.Failure(NotFound);
        }

        var gate = await tasks.LoadForCollaborationAsync(link.TaskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!gate.IsSuccess)
        {
            return Result.Failure(gate.Error!);
        }

        var task = await db.WorkTasks.FirstOrDefaultAsync(t => t.Id == link.TaskId, ct).ConfigureAwait(false);
        if (task is null)
        {
            return Result.Failure(TaskService.NotFound);
        }

        var wasPrimary = link.IsPrimary;
        db.TaskContentLinks.Remove(link);
        if (wasPrimary)
        {
            var now = clock.UtcNow;
            task.Update(
                null,
                task.Title,
                task.Notes,
                task.AssigneeId,
                task.DueDate,
                now,
                task.Priority,
                task.StartDate,
                setStartDate: false,
                task.ParentTaskId,
                setParent: false,
                task.OriginalEstimateMinutes,
                setOriginalEstimate: false,
                task.RemainingEstimateMinutes,
                setRemainingEstimate: false,
                task.ProgressPercent,
                setProgress: false,
                task.BlockCompleteWhenOpenChildren,
                task.BlockCompleteWhenMandatoryIncomplete);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<IReadOnlyList<TaskContentLinkDto>> ToDtosAsync(List<TaskContentLink> rows, SpaceRights space, CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var contentIds = rows.Select(r => r.ContentId).Distinct().ToList();
        var nodes = await db.Nodes.AsNoTracking().Where(n => contentIds.Contains(n.Id) && n.Status != ContentStatus.Trashed).ToDictionaryAsync(n => n.Id, ct).ConfigureAwait(false);
        var spaceIds = nodes.Values.Select(n => n.SpaceId).Distinct().ToList();
        var spaces = await db.Spaces.AsNoTracking().Where(s => spaceIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct).ConfigureAwait(false);
        var viewable = (await authz.FilterViewableAsync(nodes.Values.Select(n => (n.Id, n.SpaceId)).ToList(), ct).ConfigureAwait(false)).ToHashSet();
        var canEdit = space.CanWrite(PermissionAction.Edit);
        var list = new List<TaskContentLinkDto>();
        foreach (var row in rows)
        {
            if (!viewable.Contains(row.ContentId) || !nodes.TryGetValue(row.ContentId, out var node))
            {
                continue;
            }

            spaces.TryGetValue(node.SpaceId, out var sp);
            list.Add(new TaskContentLinkDto(
                row.Id,
                row.ContentId,
                node.Title,
                sp?.Key ?? string.Empty,
                node.Slug,
                row.RelationshipType,
                row.IsPrimary,
                row.CreatedAt,
                canEdit));
        }

        return list;
    }
}