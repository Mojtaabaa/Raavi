using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskRecurrenceMaterializeArgs(int Version = 1);

/// <summary>Creates open task copies for upcoming recurrence occurrences (bounded horizon).</summary>
public sealed class TaskRecurrenceMaterializeJob(WikiDbContext db, IClock clock) : ITenantJob<TaskRecurrenceMaterializeArgs>
{
    public const string RecurringJobId = "system:task-recurrence";

    public async Task ExecuteAsync(TaskRecurrenceMaterializeArgs args, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var rows = await (
                from r in db.TaskRecurrences
                join t in db.WorkTasks on r.TaskId equals t.Id
                where r.Active && t.ArchivedAt == null && t.RecurrenceSeriesId == null
                select new { Series = r, Template = t })
            .Take(500)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return;
        }

        var created = 0;
        foreach (var row in rows)
        {
            created += await MaterializeAsync(row.Series, row.Template, today, now, cancellationToken).ConfigureAwait(false);
            if (created > 2000)
            {
                break;
            }
        }

        if (created > 0)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<int> MaterializeAsync(TaskRecurrence series, WorkTask template, DateOnly today, DateTimeOffset now, CancellationToken ct)
    {
        var horizon = today.AddDays(TaskRecurrence.MaxHorizonDays);
        var from = series.AnchorDate;
        if (series.LastMaterializedOccurrence is { } last
            && DateOnly.TryParseExact(last, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lastDate))
        {
            from = lastDate.AddDays(1);
        }

        if (from < today.AddDays(-7))
        {
            from = today.AddDays(-7);
        }

        var rule = series.Rule;
        var existing = (await db.WorkTasks.AsNoTracking()
            .Where(t => t.RecurrenceSeriesId == template.Id)
            .Select(t => t.RecurrenceOccurrence!)
            .ToListAsync(ct).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal);

        var templateAnchorKey = template.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            ?? template.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var made = 0;
        string? lastOcc = series.LastMaterializedOccurrence;
        foreach (var occurrence in RecurrenceExpander.StartDates(series.AnchorDate, rule, from, horizon))
        {
            if (made >= TaskRecurrence.MaxMaterializePerRun)
            {
                break;
            }

            var key = occurrence.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (existing.Contains(key))
            {
                lastOcc = key;
                continue;
            }

            if (templateAnchorKey is not null && string.Equals(templateAnchorKey, key, StringComparison.Ordinal))
            {
                lastOcc = key;
                continue;
            }

            var due = occurrence.AddDays(series.DueOffsetDays);
            var assignees = await db.TaskAssignees.AsNoTracking()
                .Where(a => a.TaskId == template.Id && a.RemovedAt == null)
                .ToListAsync(ct).ConfigureAwait(false);

            var task = WorkTask.Create(
                template.SpaceId,
                template.ContentId,
                template.Title,
                template.Notes,
                template.AssigneeId,
                due,
                template.CreatedBy,
                now,
                template.Priority,
                occurrence,
                parentTaskId: null,
                template.OriginalEstimateMinutes,
                template.RemainingEstimateMinutes,
                template.ProgressPercent,
                template.BlockCompleteWhenOpenChildren,
                template.BlockCompleteWhenMandatoryIncomplete);
            if (template.WorkflowDefinitionId is { } defId && template.StatusId is { } statusId && template.WorkflowVersion is { } ver)
            {
                task.BindWorkflow(defId, ver, statusId);
            }

            task.MarkRecurrenceInstance(template.Id, key, now);
            db.WorkTasks.Add(task);
            foreach (var a in assignees)
            {
                db.TaskAssignees.Add(TaskAssignee.Assign(task.Id, a.UserId, a.Role, a.IsPrimary, template.CreatedBy, now));
            }

            db.Publish(WikiEventTypes.TaskCreated, new WikiEvent(template.SpaceId, task.ContentId, template.CreatedBy, task.Title, null, task.Id), now);
            existing.Add(key);
            lastOcc = key;
            made++;
        }

        if (lastOcc is not null)
        {
            series.MarkMaterialized(lastOcc);
        }

        return made;
    }
}