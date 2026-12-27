using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskReminderDto(int MinutesBefore, bool InApp, bool Email);

public sealed record TaskRemindersRequest(IReadOnlyList<TaskReminderDto>? Reminders, string? DueDate = null);

public sealed class TaskReminderService(WikiDbContext db, TaskService tasks, IClock clock)
{
    public static readonly Error NoDueDate = new("task.reminder_no_due", "Set a due date before adding reminders.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskReminderDto>>> ListAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskReminderDto>>.Failure(loaded.Error!);
        }

        var rows = await db.TaskReminders.AsNoTracking()
            .Where(r => r.TaskId == taskId)
            .OrderBy(r => r.MinutesBefore)
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskReminderDto>>.Success(rows.Select(r => new TaskReminderDto(r.MinutesBefore, r.InApp, r.Email)).ToList());
    }

    public async Task<Result<IReadOnlyList<TaskReminderDto>>> ReplaceAsync(Guid taskId, TaskRemindersRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskReminderDto>>.Failure(loaded.Error!);
        }

        var (task, _) = loaded.Value;
        if (task.DueDate is null && !string.IsNullOrWhiteSpace(body.DueDate))
        {
            if (!DateOnly.TryParse(body.DueDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                return Result<IReadOnlyList<TaskReminderDto>>.Failure(
                    new Error("task.reminder_invalid_due", "Due date is invalid.", ErrorKind.Validation));
            }

            var tracked = await db.WorkTasks.FirstAsync(t => t.Id == taskId, ct).ConfigureAwait(false);
            var now = clock.UtcNow;
            tracked.Update(
                tracked.ContentId,
                tracked.Title,
                tracked.Notes,
                tracked.AssigneeId,
                parsed,
                now,
                tracked.Priority,
                tracked.StartDate,
                setStartDate: true);
            task = tracked;
        }

        if (task.DueDate is null)
        {
            return Result<IReadOnlyList<TaskReminderDto>>.Failure(NoDueDate);
        }

        var inputs = body.Reminders ?? [];
        if (inputs.Count > TaskReminder.MaxPerTask)
        {
            return Result<IReadOnlyList<TaskReminderDto>>.Failure(
                new Error("task.reminder_invalid", $"At most {TaskReminder.MaxPerTask} reminders per task.", ErrorKind.Validation));
        }

        try
        {
            var existing = await db.TaskReminders.Where(r => r.TaskId == taskId).ToListAsync(ct).ConfigureAwait(false);
            db.TaskReminders.RemoveRange(existing);
            foreach (var i in inputs)
            {
                db.TaskReminders.Add(TaskReminder.Create(taskId, i.MinutesBefore, i.InApp, i.Email));
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return await ListAsync(taskId, ct).ConfigureAwait(false);
        }
        catch (DomainException ex)
        {
            return Result<IReadOnlyList<TaskReminderDto>>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }
}