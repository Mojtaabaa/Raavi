using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed class TaskAiContextReader(WikiDbContext db, SpaceService spaces, WikiAuthorizer authz, IPrincipalDirectory directory) : ITaskAiContextReader
{
    public const int DefaultMax = 40;

    public async Task<IReadOnlyList<TaskAiSummary>> ListAsync(string? spaceKey, int max, CancellationToken cancellationToken)
    {
        max = Math.Clamp(max, 1, DefaultMax);
        var q = db.WorkTasks.AsNoTracking().Where(t => t.ArchivedAt == null);
        if (spaceKey is not null)
        {
            var space = await spaces.LoadAsync(spaceKey, requireView: true, cancellationToken).ConfigureAwait(false);
            if (space is null || !space.CanView)
            {
                return [];
            }

            q = q.Where(t => t.SpaceId == space.Space.Id);
        }
        else
        {
            var visible = await VisibleSpaceIdsAsync(cancellationToken).ConfigureAwait(false);
            if (visible.Count == 0)
            {
                return [];
            }

            q = q.Where(t => visible.Contains(t.SpaceId));
        }

        var rows = await q.OrderByDescending(t => t.UpdatedAt).Take(max).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ToSummariesAsync(rows, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<TaskAiRisk>> ListRisksAsync(string? spaceKey, int max, CancellationToken cancellationToken)
    {
        max = Math.Clamp(max, 1, 50);
        var q = db.WorkTasks.AsNoTracking().Where(t => t.ArchivedAt == null && t.Status == WorkTaskStatus.Open);
        if (spaceKey is not null)
        {
            var space = await spaces.LoadAsync(spaceKey, requireView: true, cancellationToken).ConfigureAwait(false);
            if (space is null || !space.CanView)
            {
                return [];
            }

            q = q.Where(t => t.SpaceId == space.Space.Id);
        }
        else
        {
            var visible = await VisibleSpaceIdsAsync(cancellationToken).ConfigureAwait(false);
            q = q.Where(t => visible.Contains(t.SpaceId));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await q.OrderBy(t => t.DueDate).Take(max * 3).ToListAsync(cancellationToken).ConfigureAwait(false);
        var spaceKeys = await db.Spaces.AsNoTracking().Where(s => rows.Select(r => r.SpaceId).Distinct().Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Key, cancellationToken).ConfigureAwait(false);
        var risks = new List<TaskAiRisk>();
        foreach (var t in rows)
        {
            if (t.DueDate is { } d && d < today)
            {
                risks.Add(new TaskAiRisk(t.Id, t.Title, spaceKeys[t.SpaceId], "overdue", $"Due {d:yyyy-MM-dd}"));
            }

            if (t.AssigneeId is null && !await db.TaskAssignees.AsNoTracking().AnyAsync(a => a.TaskId == t.Id && a.RemovedAt == null && a.Role == TaskAssigneeRoles.Responsible, cancellationToken).ConfigureAwait(false))
            {
                risks.Add(new TaskAiRisk(t.Id, t.Title, spaceKeys[t.SpaceId], "no_responsible", "No Responsible assignee"));
            }

            if (t.SlaBreachedAt is not null)
            {
                risks.Add(new TaskAiRisk(t.Id, t.Title, spaceKeys[t.SpaceId], "sla_breached", "SLA resolve-by passed"));
            }

            if (risks.Count >= max)
            {
                break;
            }
        }

        return risks;
    }

    public async Task<IReadOnlyList<TaskAiAssigneeCandidate>> RecommendAssigneesAsync(Guid taskId, int max, CancellationToken cancellationToken)
    {
        max = Math.Clamp(max, 1, 10);
        var task = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken).ConfigureAwait(false);
        if (task is null || task.ArchivedAt is not null)
        {
            return [];
        }

        var spaceRow = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == task.SpaceId, cancellationToken).ConfigureAwait(false);
        if (spaceRow is null)
        {
            return [];
        }

        var space = await spaces.LoadAsync(spaceRow.Key, requireView: true, cancellationToken).ConfigureAwait(false);
        if (space is null || !space.CanView)
        {
            return [];
        }

        var assignees = await (
                from a in db.TaskAssignees.AsNoTracking()
                join t in db.WorkTasks.AsNoTracking() on a.TaskId equals t.Id
                where t.SpaceId == task.SpaceId && a.RemovedAt == null
                select a.UserId)
            .Distinct()
            .Take(max * 3)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (assignees.Count == 0)
        {
            return [];
        }

        var open = await db.WorkTasks.AsNoTracking()
            .Where(t => t.SpaceId == task.SpaceId && t.Status == WorkTaskStatus.Open && t.ArchivedAt == null)
            .Where(t => t.AssigneeId != null)
            .GroupBy(t => t.AssigneeId!.Value)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var openMap = open.ToDictionary(x => x.UserId, x => x.Count);
        var names = await directory.GetUserNamesAsync(assignees, cancellationToken).ConfigureAwait(false);
        return assignees
            .OrderBy(id => openMap.GetValueOrDefault(id))
            .Select(id => new TaskAiAssigneeCandidate(
                id,
                names.GetValueOrDefault(id),
                openMap.GetValueOrDefault(id),
                "Fewer open assigned tasks in this space"))
            .Take(max)
            .ToList();
    }

    private async Task<HashSet<Guid>> VisibleSpaceIdsAsync(CancellationToken cancellationToken)
    {
        var principal = await authz.PrincipalAsync(cancellationToken).ConfigureAwait(false);
        var spaces = await db.Spaces.AsNoTracking().Where(s => s.Status == SpaceStatus.Active).Select(s => s).ToListAsync(cancellationToken).ConfigureAwait(false);
        var visible = new HashSet<Guid>();
        foreach (var s in spaces)
        {
            if ((await authz.GetSpaceRightsAsync(s, principal, cancellationToken).ConfigureAwait(false)).CanView)
            {
                visible.Add(s.Id);
            }
        }

        return visible;
    }

    private async Task<IReadOnlyList<TaskAiSummary>> ToSummariesAsync(List<WorkTask> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var spaceIds = rows.Select(r => r.SpaceId).Distinct().ToList();
        var spaceMap = await db.Spaces.AsNoTracking().Where(s => spaceIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => (s.Key, s.Name), cancellationToken).ConfigureAwait(false);
        var assigneeIds = rows.Select(r => r.AssigneeId).OfType<Guid>().Distinct().ToList();
        var names = await directory.GetUserNamesAsync(assigneeIds, cancellationToken).ConfigureAwait(false);
        var statusIds = rows.Select(r => r.StatusId).OfType<Guid>().Distinct().ToList();
        var wfNames = statusIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.TaskWorkflowStatuses.AsNoTracking().Where(s => statusIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return rows.Select(t =>
        {
            var sp = spaceMap[t.SpaceId];
            return new TaskAiSummary(
                t.Id, t.Title, t.Status.ToString(), t.Priority.ToString(),
                t.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.AssigneeId is { } a ? names.GetValueOrDefault(a) : null,
                sp.Key, sp.Name,
                t.Status == WorkTaskStatus.Open && t.DueDate is { } d && d < today,
                t.StatusId is { } sid ? wfNames.GetValueOrDefault(sid) : null);
        }).ToList();
    }
}

public sealed class TaskAiWriter(SpaceService spaces, TaskService tasks) : ITaskAiWriter
{
    public async Task<bool> CanCreateInSpaceAsync(string spaceKey, CancellationToken cancellationToken)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, cancellationToken).ConfigureAwait(false);
        return space is not null && space.CanWrite(PermissionAction.Edit);
    }

    public async Task<Result<Guid>> CreateAsync(string spaceKey, TaskAiCreateInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var request = new TaskRequest(
            input.Title,
            input.Notes,
            input.AssigneeId,
            input.DueDate,
            input.ContentId,
            input.Priority);
        var created = await tasks.CreateAsync(spaceKey, request, cancellationToken).ConfigureAwait(false);
        return created.IsSuccess
            ? Result<Guid>.Success(created.Value.Id)
            : Result<Guid>.Failure(created.Error!);
    }
}

public sealed class CalendarEventNotesReader(WikiDbContext db, CalendarService calendar, IPageTextReader pages) : ICalendarEventNotesReader
{
    public async Task<CalendarEventNotes?> ReadAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var loaded = await calendar.LoadEventAccessAsync(eventId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return null;
        }

        var (ev, _, grant) = loaded.Value;
        if (grant < CalendarGrant.View)
        {
            return null;
        }

        string? spaceKey = null;
        if (ev.SpaceId is { } sid)
        {
            spaceKey = await db.Spaces.AsNoTracking().Where(s => s.Id == sid).Select(s => s.Key).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        }

        var body = (ev.Description ?? string.Empty).Trim();
        if (ev.LinkedPageId is { } pageId)
        {
            var page = await pages.ReadAsync(pageId, cancellationToken).ConfigureAwait(false);
            if (page is not null)
            {
                body = string.IsNullOrWhiteSpace(body) ? page.Text : $"{body}\n\n{page.Text}";
            }
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        return new CalendarEventNotes(ev.Id, ev.Title, body.Length > 12_000 ? body[..12_000] : body, spaceKey, ev.LinkedPageId);
    }
}