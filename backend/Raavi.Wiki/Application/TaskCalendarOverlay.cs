using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Calendar;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Native tasks on the calendar (overlay only — tasks remain authoritative in wiki.Tasks).</summary>
public sealed class TaskCalendarOverlay(WikiDbContext db, WikiAuthorizer authz) : ICalendarOverlaySource
{
    public const int MaxOverlay = 200;

    public string Kind => "Task";

    public async Task<IReadOnlyList<CalendarOverlayOccurrence>> GetOccurrencesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var viewable = (await authz.ViewableSpaceIdsAsync(cancellationToken).ConfigureAwait(false)).ToList();
        if (viewable.Count == 0)
        {
            return [];
        }

        var spaces = await db.Spaces.AsNoTracking()
            .Where(s => viewable.Contains(s.Id))
            .Select(s => new { s.Id, s.Key, s.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var spaceMap = spaces.ToDictionary(s => s.Id);

        var tasks = await db.WorkTasks.AsNoTracking()
            .Where(t => viewable.Contains(t.SpaceId) && t.ArchivedAt == null
                && (t.DueDate != null || t.StartDate != null)
                && ((t.DueDate != null && t.DueDate >= from && t.DueDate <= to)
                    || (t.StartDate != null && t.StartDate >= from && t.StartDate <= to)
                    || (t.StartDate != null && t.DueDate != null && t.StartDate <= to && t.DueDate >= from)))
            .OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.StartDate)
            .Take(MaxOverlay)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (tasks.Count == 0)
        {
            return [];
        }

        var statusIds = tasks.Select(t => t.StatusId).OfType<Guid>().Distinct().ToList();
        var colors = statusIds.Count == 0
            ? new Dictionary<Guid, string?>()
            : await db.TaskWorkflowStatuses.AsNoTracking()
                .Where(s => statusIds.Contains(s.Id))
                .Select(s => new { s.Id, s.Color })
                .ToDictionaryAsync(x => x.Id, x => x.Color, cancellationToken).ConfigureAwait(false);

        var rights = new Dictionary<Guid, SpaceRights>();
        foreach (var spaceId in tasks.Select(t => t.SpaceId).Distinct())
        {
            if (!spaceMap.TryGetValue(spaceId, out var row))
            {
                continue;
            }

            var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == spaceId, cancellationToken).ConfigureAwait(false);
            rights[spaceId] = await authz.GetSpaceRightsAsync(space, cancellationToken).ConfigureAwait(false);
        }

        var list = new List<CalendarOverlayOccurrence>(tasks.Count);
        foreach (var t in tasks)
        {
            if (!spaceMap.TryGetValue(t.SpaceId, out var sp))
            {
                continue;
            }

            var start = t.StartDate ?? t.DueDate;
            var end = t.DueDate ?? t.StartDate;
            if (start is null || end is null)
            {
                continue;
            }

            if (end < from || start > to)
            {
                continue;
            }

            var inv = CultureInfo.InvariantCulture;
            var startIso = start.Value.ToString("yyyy-MM-dd", inv);
            var endIso = end.Value.ToString("yyyy-MM-dd", inv);
            var canEdit = rights.TryGetValue(t.SpaceId, out var r) && r.CanWrite(PermissionAction.Edit);
            var color = t.StatusId is { } sid ? colors.GetValueOrDefault(sid) : null;
            list.Add(new CalendarOverlayOccurrence(
                "Task",
                t.Id.ToString(),
                t.Title,
                null,
                AllDay: true,
                startIso,
                null,
                endIso,
                null,
                "UTC",
                null,
                FreeBusyOnly: false,
                sp.Key,
                sp.Name,
                canEdit,
                color));
        }

        return list;
    }
}