using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskRecurrenceDto(
    bool Active,
    string AnchorDate,
    int DueOffsetDays,
    string Frequency,
    int Interval,
    int WeekDays,
    string Calendar,
    string? Until,
    int? Count,
    int MonthWeek,
    string? LastMaterializedOccurrence);

public sealed record TaskRecurrenceRequest(
    bool? Active,
    string? AnchorDate,
    int? DueOffsetDays,
    string? Frequency,
    int? Interval,
    int? WeekDays,
    string? Calendar,
    string? Until,
    int? Count,
    int? MonthWeek);

public sealed record TaskRecurrenceInstanceDto(Guid TaskId, string Occurrence, string? DueDate, string Status);

public sealed class TaskRecurrenceService(WikiDbContext db, TaskService tasks, IClock clock)
{
    public static readonly Error NotSeries = new("task.recurrence_not_series", "Recurring rules belong on the series task, not a materialized copy.", ErrorKind.Validation);

    public async Task<Result<TaskRecurrenceDto?>> GetAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskRecurrenceDto?>.Failure(loaded.Error!);
        }

        var row = await db.TaskRecurrences.AsNoTracking().FirstOrDefaultAsync(r => r.TaskId == taskId, ct).ConfigureAwait(false);
        return Result<TaskRecurrenceDto?>.Success(row is null ? null : ToDto(row));
    }

    public async Task<Result<IReadOnlyList<TaskRecurrenceInstanceDto>>> ListInstancesAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<TaskRecurrenceInstanceDto>>.Failure(loaded.Error!);
        }

        var rows = await db.WorkTasks.AsNoTracking()
            .Where(t => t.RecurrenceSeriesId == taskId && t.ArchivedAt == null)
            .OrderBy(t => t.RecurrenceOccurrence)
            .Select(t => new TaskRecurrenceInstanceDto(
                t.Id,
                t.RecurrenceOccurrence!,
                t.DueDate == null ? null : t.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.Status.ToString()))
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<TaskRecurrenceInstanceDto>>.Success(rows);
    }

    public async Task<Result<TaskRecurrenceDto>> UpsertAsync(Guid taskId, TaskRecurrenceRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskRecurrenceDto>.Failure(loaded.Error!);
        }

        var (task, _) = loaded.Value;
        if (task.IsRecurrenceInstance)
        {
            return Result<TaskRecurrenceDto>.Failure(NotSeries);
        }

        if (task.ParentTaskId is not null)
        {
            return Result<TaskRecurrenceDto>.Failure(new Error("task.recurrence_invalid", "Configure repeat on a root task.", ErrorKind.Validation));
        }

        try
        {
            var anchor = ResolveAnchor(body.AnchorDate, task);
            var rule = ParseRule(body, anchor);
            var dueOffset = body.DueOffsetDays ?? 0;
            var active = body.Active ?? true;
            var now = clock.UtcNow;
            var existing = await db.TaskRecurrences.FirstOrDefaultAsync(r => r.TaskId == taskId, ct).ConfigureAwait(false);
            if (existing is null)
            {
                db.TaskRecurrences.Add(TaskRecurrence.Create(taskId, anchor, dueOffset, rule, now));
            }
            else
            {
                existing.Replace(anchor, dueOffset, rule, active, now);
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            var saved = await db.TaskRecurrences.AsNoTracking().FirstAsync(r => r.TaskId == taskId, ct).ConfigureAwait(false);
            return Result<TaskRecurrenceDto>.Success(ToDto(saved));
        }
        catch (DomainException ex)
        {
            return Result<TaskRecurrenceDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
    }

    public async Task<Result> RemoveAsync(Guid taskId, CancellationToken ct)
    {
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        var row = await db.TaskRecurrences.FirstOrDefaultAsync(r => r.TaskId == taskId, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Success();
        }

        row.Deactivate(clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    internal static DateOnly ResolveAnchor(string? raw, WorkTask task)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            return DateOnly.Parse(raw.Trim(), CultureInfo.InvariantCulture);
        }

        if (task.DueDate is { } due)
        {
            return due;
        }

        if (task.StartDate is { } start)
        {
            return start;
        }

        throw new DomainException("task.recurrence_no_anchor", "Set a due or start date, or provide an anchor date.");
    }

    internal static RecurrenceRule ParseRule(TaskRecurrenceRequest body, DateOnly anchor)
    {
        if (!Enum.TryParse<RecurrenceFrequency>(body.Frequency ?? "None", true, out var freq))
        {
            throw new DomainException("task.recurrence_invalid", "Repeat frequency is not valid.");
        }

        if (!Enum.TryParse<RecurrenceCalendar>(body.Calendar ?? "Gregorian", true, out var cal))
        {
            throw new DomainException("task.recurrence_invalid", "Calendar is not valid.");
        }

        DateOnly? until = null;
        if (!string.IsNullOrWhiteSpace(body.Until))
        {
            until = DateOnly.Parse(body.Until.Trim(), CultureInfo.InvariantCulture);
        }

        return new RecurrenceRule(freq, body.Interval ?? 1, body.WeekDays ?? 0, cal, until, body.Count, body.MonthWeek ?? 0);
    }

    private static TaskRecurrenceDto ToDto(TaskRecurrence r) => new(
        r.Active,
        r.AnchorDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        r.DueOffsetDays,
        r.Frequency.ToString(),
        r.Interval,
        r.WeekDays,
        r.Calendar.ToString(),
        r.Until?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        r.Count,
        r.MonthWeek,
        r.LastMaterializedOccurrence);
}