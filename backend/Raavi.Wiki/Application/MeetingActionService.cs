using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record MeetingActionRequest(string? Title, string? Notes, DateOnly? DueDate, Guid? AssigneeId);

/// <summary>Manual meeting → task capture (Stage D3).</summary>
public sealed class MeetingActionService(
    WikiDbContext db,
    CalendarService calendar,
    SpaceService spaces,
    TaskService tasks,
    ICurrentUser current,
    IClock clock)
{
    public static readonly Error NotMeeting = new("meeting.not_meeting", "Action items can only be captured from meetings.", ErrorKind.Validation);
    public static readonly Error SpaceRequired = new("meeting.space_required", "This meeting is not on a space calendar.", ErrorKind.Validation);
    public static readonly Error TitleRequired = new("meeting.title_required", "A title is required.", ErrorKind.Validation);
    public static readonly Error Cap = new("meeting.action_cap", "Too many action items for this meeting.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskDto>>> ListAsync(Guid eventId, CancellationToken ct)
    {
        var access = await calendar.LoadEventAccessAsync(eventId, ct).ConfigureAwait(false);
        if (!access.IsSuccess)
        {
            return Result<IReadOnlyList<TaskDto>>.Failure(access.Error!);
        }

        if (access.Value.Event.Type != CalendarEventType.Meeting)
        {
            return Result<IReadOnlyList<TaskDto>>.Success([]);
        }

        var caps = await db.TaskMeetingCaptures.AsNoTracking()
            .Where(c => c.CalendarEventId == eventId)
            .OrderByDescending(c => c.CreatedAt)
            .Take(TaskMeetingCapture.MaxPerMeeting)
            .ToListAsync(ct).ConfigureAwait(false);
        var items = new List<TaskDto>(caps.Count);
        foreach (var cap in caps)
        {
            var task = await tasks.GetAsync(cap.TaskId, ct).ConfigureAwait(false);
            if (task.IsSuccess)
            {
                items.Add(task.Value);
            }
        }

        return Result<IReadOnlyList<TaskDto>>.Success(items);
    }

    public async Task<Result<TaskDto>> CaptureAsync(Guid eventId, MeetingActionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var access = await calendar.LoadEventAccessAsync(eventId, ct).ConfigureAwait(false);
        if (!access.IsSuccess)
        {
            return Result<TaskDto>.Failure(access.Error!);
        }

        var (ev, _, grant) = access.Value;
        if (!calendar.EventEditAllowed(grant, ev.CreatedBy))
        {
            return Result<TaskDto>.Failure(WikiErrors.Forbidden);
        }

        if (ev.Type != CalendarEventType.Meeting)
        {
            return Result<TaskDto>.Failure(NotMeeting);
        }

        if (ev.SpaceId is not { } spaceId)
        {
            return Result<TaskDto>.Failure(SpaceRequired);
        }

        var spaceRow = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == spaceId, ct).ConfigureAwait(false);
        if (spaceRow is null)
        {
            return Result<TaskDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var space = await spaces.LoadAsync(spaceRow.Key, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var title = (request.Title ?? string.Empty).Trim();
        if (title.Length == 0)
        {
            return Result<TaskDto>.Failure(TitleRequired);
        }

        var count = await db.TaskMeetingCaptures.CountAsync(c => c.CalendarEventId == eventId, ct).ConfigureAwait(false);
        if (count >= TaskMeetingCapture.MaxPerMeeting)
        {
            return Result<TaskDto>.Failure(Cap);
        }

        var noteLines = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            noteLines.Add(request.Notes.Trim());
        }

        noteLines.Add($"Meeting: {ev.Title} ({ev.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)})");
        var notes = string.Join(Environment.NewLine, noteLines);

        var taskReq = new TaskRequest(
            title,
            notes,
            request.AssigneeId,
            request.DueDate,
            ev.LinkedPageId,
            Assignees: request.AssigneeId is { } aid ? [new TaskAssigneeWrite(aid, TaskAssigneeRoles.Responsible, true)] : null);

        var created = await tasks.CreateAsync(spaceRow.Key, taskReq, ct).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return created;
        }

        var now = clock.UtcNow;
        db.TaskMeetingCaptures.Add(TaskMeetingCapture.Create(eventId, created.Value.Id, current.UserId, now));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return created;
    }
}