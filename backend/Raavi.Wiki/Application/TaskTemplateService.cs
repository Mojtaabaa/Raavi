using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskTemplateDto(Guid Id, string Name, string? Description, Guid? PrimaryCategoryId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record TaskTemplateDetailDto(Guid Id, string SpaceKey, string Name, string? Description, TaskTemplatePayload Payload, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record TaskTemplateWrite(string? Name, string? Description, TaskTemplatePayload? Payload);

public sealed record TaskTemplateSaveRequest(string? Name, string? Description);

public sealed record TaskFromTemplateRequest(
    string? Title,
    Guid? ContentId,
    Guid? AssigneeId,
    string? DueDate,
    string? StartDate,
    Guid? PrimaryCategoryId = null,
    bool SetPrimaryCategory = false,
    string? Visibility = null,
    bool SetVisibility = false);

public sealed record TaskTemplatePayload(
    string? Title,
    string? Notes,
    string? Priority,
    int? OriginalEstimateMinutes,
    int? RemainingEstimateMinutes,
    bool? BlockCompleteWhenOpenChildren,
    bool? BlockCompleteWhenMandatoryIncomplete,
    int? DueOffsetDays,
    int? StartOffsetDays,
    IReadOnlyList<TaskTemplateChecklistPayload>? Checklists,
    IReadOnlyList<TaskReminderDto>? Reminders,
    Guid? PrimaryCategoryId = null,
    string? Visibility = null);

public sealed record TaskTemplateChecklistPayload(string Title, IReadOnlyList<TaskTemplateChecklistItemPayload> Items);

public sealed record TaskTemplateChecklistItemPayload(string Title, bool IsRequired);

public sealed class TaskTemplateService(
    WikiDbContext db,
    SpaceService spaces,
    TaskService tasks,
    TaskChecklistService checklists,
    TaskReminderService reminders,
    TaskCategoryAssignmentService categoryAssignment,
    ICurrentUser current,
    IClock clock)
{
    public const int MaxChecklists = 20;
    public const int MaxItemsPerChecklist = 50;

    public static readonly Error NotFound = new("task.template_not_found", "Template not found.", ErrorKind.NotFound);
    public static readonly Error Limit = new("task.template_limit", "This space already has the maximum number of task templates.", ErrorKind.Validation);

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<Result<IReadOnlyList<TaskTemplateDto>>> ListAsync(string spaceKey, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<IReadOnlyList<TaskTemplateDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        var rows = await db.TaskTemplates.AsNoTracking()
            .Where(t => t.SpaceId == space.Space.Id)
            .OrderBy(t => t.Name)
            .ToListAsync(ct).ConfigureAwait(false);
        var dtos = rows.Select(t =>
        {
            var payload = Deserialize(t.PayloadJson);
            return new TaskTemplateDto(t.Id, t.Name, t.Description, payload.PrimaryCategoryId, t.CreatedAt, t.UpdatedAt);
        }).ToList();
        return Result<IReadOnlyList<TaskTemplateDto>>.Success(dtos);
    }

    public async Task<Result<TaskTemplateDetailDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.TaskTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<TaskTemplateDetailDto>.Failure(NotFound);
        }

        var key = await db.Spaces.AsNoTracking().Where(s => s.Id == row.SpaceId).Select(s => s.Key).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (key is null)
        {
            return Result<TaskTemplateDetailDto>.Failure(NotFound);
        }

        var space = await spaces.LoadAsync(key, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskTemplateDetailDto>.Failure(WikiErrors.Forbidden);
        }

        return Result<TaskTemplateDetailDto>.Success(ToDetail(row, key));
    }

    public async Task<Result<TaskTemplateDetailDto>> CreateAsync(string spaceKey, TaskTemplateWrite body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskTemplateDetailDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanWrite(PermissionAction.Edit))
        {
            return Result<TaskTemplateDetailDto>.Failure(WikiErrors.Forbidden);
        }

        var count = await db.TaskTemplates.CountAsync(t => t.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (count >= TaskTemplate.MaxPerSpace)
        {
            return Result<TaskTemplateDetailDto>.Failure(Limit);
        }

        try
        {
            var payload = await ValidatePayloadAsync(body.Payload, ct).ConfigureAwait(false);
            var now = clock.UtcNow;
            var row = TaskTemplate.Create(space.Space.Id, body.Name ?? payload.Title ?? "Task", body.Description, Serialize(payload), current.UserId, now);
            db.TaskTemplates.Add(row);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskTemplateDetailDto>.Success(ToDetail(row, space.Space.Key));
        }
        catch (DomainException ex)
        {
            return Result<TaskTemplateDetailDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateException)
        {
            return Result<TaskTemplateDetailDto>.Failure(new Error("task.template_duplicate", "A template with that name already exists in this space.", ErrorKind.Validation));
        }
    }

    public async Task<Result<TaskTemplateDetailDto>> UpdateAsync(Guid id, TaskTemplateWrite body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var row = await db.TaskTemplates.FirstOrDefaultAsync(t => t.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<TaskTemplateDetailDto>.Failure(NotFound);
        }

        var key = await db.Spaces.AsNoTracking().Where(s => s.Id == row.SpaceId).Select(s => s.Key).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (key is null)
        {
            return Result<TaskTemplateDetailDto>.Failure(NotFound);
        }

        var space = await spaces.LoadAsync(key, requireView: true, ct).ConfigureAwait(false);
        if (space is null || !space.CanWrite(PermissionAction.Edit))
        {
            return Result<TaskTemplateDetailDto>.Failure(WikiErrors.Forbidden);
        }

        try
        {
            var payload = await ValidatePayloadAsync(body.Payload, ct).ConfigureAwait(false);
            row.Update(body.Name ?? row.Name, body.Description ?? row.Description, Serialize(payload), clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<TaskTemplateDetailDto>.Success(ToDetail(row, key));
        }
        catch (DomainException ex)
        {
            return Result<TaskTemplateDetailDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }
        catch (DbUpdateException)
        {
            return Result<TaskTemplateDetailDto>.Failure(new Error("task.template_duplicate", "A template with that name already exists in this space.", ErrorKind.Validation));
        }
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var row = await db.TaskTemplates.FirstOrDefaultAsync(t => t.Id == id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Failure(NotFound);
        }

        var key = await db.Spaces.AsNoTracking().Where(s => s.Id == row.SpaceId).Select(s => s.Key).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (key is null)
        {
            return Result.Failure(NotFound);
        }

        var space = await spaces.LoadAsync(key, requireView: true, ct).ConfigureAwait(false);
        if (space is null || !space.CanWrite(PermissionAction.Edit))
        {
            return Result.Failure(WikiErrors.Forbidden);
        }

        db.TaskTemplates.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<TaskTemplateDetailDto>> SaveFromTaskAsync(Guid taskId, TaskTemplateSaveRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await tasks.LoadForCollaborationAsync(taskId, ct, requireEdit: true).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<TaskTemplateDetailDto>.Failure(loaded.Error!);
        }

        var (task, space) = loaded.Value;
        if (task.IsRecurrenceInstance)
        {
            return Result<TaskTemplateDetailDto>.Failure(new Error("task.template_invalid", "Save a template from the series task or a normal task.", ErrorKind.Validation));
        }

        if (!space.CanWrite(PermissionAction.Edit))
        {
            return Result<TaskTemplateDetailDto>.Failure(WikiErrors.Forbidden);
        }

        var count = await db.TaskTemplates.CountAsync(t => t.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (count >= TaskTemplate.MaxPerSpace)
        {
            return Result<TaskTemplateDetailDto>.Failure(Limit);
        }

        var payload = await CapturePayloadAsync(task, ct).ConfigureAwait(false);
        var name = string.IsNullOrWhiteSpace(body.Name) ? task.Title : body.Name!.Trim();
        return await CreateAsync(space.Space.Key, new TaskTemplateWrite(name, body.Description, payload), ct).ConfigureAwait(false);
    }

    public async Task<Result<TaskDto>> CreateFromTemplateAsync(string spaceKey, Guid templateId, TaskFromTemplateRequest? body, CancellationToken ct)
    {
        var template = await db.TaskTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == templateId, ct).ConfigureAwait(false);
        if (template is null)
        {
            return Result<TaskDto>.Failure(NotFound);
        }

        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanWrite(PermissionAction.Edit) || template.SpaceId != space.Space.Id)
        {
            return Result<TaskDto>.Failure(WikiErrors.Forbidden);
        }

        var payload = Deserialize(template.PayloadJson);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        DateOnly? due = ParseDate(body?.DueDate);
        DateOnly? start = ParseDate(body?.StartDate);
        if (due is null && payload.DueOffsetDays is { } dueOff)
        {
            due = today.AddDays(dueOff);
        }

        if (start is null && payload.StartOffsetDays is { } startOff)
        {
            start = today.AddDays(startOff);
        }

        var title = string.IsNullOrWhiteSpace(body?.Title) ? payload.Title ?? template.Name : body.Title.Trim();
        var categoryId = body is { SetPrimaryCategory: true } ? body.PrimaryCategoryId : payload.PrimaryCategoryId;
        var setCategory = body is { SetPrimaryCategory: true } || categoryId is not null;
        var visibility = body is { SetVisibility: true } ? body.Visibility : payload.Visibility;
        var setVisibility = body is { SetVisibility: true } || !string.IsNullOrWhiteSpace(payload.Visibility);
        var create = await tasks.CreateAsync(spaceKey, new TaskRequest(
            title,
            payload.Notes,
            body?.AssigneeId,
            due,
            body?.ContentId,
            payload.Priority,
            start,
            ParentTaskId: null,
            payload.OriginalEstimateMinutes,
            payload.RemainingEstimateMinutes,
            ProgressPercent: null,
            BlockCompleteWhenOpenChildren: payload.BlockCompleteWhenOpenChildren,
            BlockCompleteWhenMandatoryIncomplete: payload.BlockCompleteWhenMandatoryIncomplete,
            PrimaryCategoryId: categoryId,
            SetPrimaryCategory: setCategory,
            Visibility: visibility,
            SetVisibility: setVisibility), ct).ConfigureAwait(false);
        if (!create.IsSuccess)
        {
            return create;
        }

        var taskId = create.Value!.Id;
        if (payload.Checklists is { Count: > 0 })
        {
            var order = 0;
            foreach (var list in payload.Checklists)
            {
                var listRes = await checklists.CreateChecklistAsync(taskId, new TaskChecklistWrite(list.Title, order++), ct).ConfigureAwait(false);
                if (!listRes.IsSuccess)
                {
                    return Result<TaskDto>.Failure(listRes.Error!);
                }

                var itemOrder = 0;
                foreach (var item in list.Items)
                {
                    var itemRes = await checklists.AddItemAsync(listRes.Value!.Id, new TaskChecklistItemWrite(item.Title, item.IsRequired, itemOrder++, false), ct).ConfigureAwait(false);
                    if (!itemRes.IsSuccess)
                    {
                        return Result<TaskDto>.Failure(itemRes.Error!);
                    }
                }
            }
        }

        if (due is not null && payload.Reminders is { Count: > 0 })
        {
            var rem = await reminders.ReplaceAsync(taskId, new TaskRemindersRequest(payload.Reminders), ct).ConfigureAwait(false);
            if (!rem.IsSuccess)
            {
                return Result<TaskDto>.Failure(rem.Error!);
            }
        }

        return await tasks.GetAsync(taskId, ct).ConfigureAwait(false);
    }

    private async Task<TaskTemplatePayload> CapturePayloadAsync(WorkTask task, CancellationToken ct)
    {
        var lists = await db.TaskChecklists.AsNoTracking().Where(c => c.TaskId == task.Id).OrderBy(c => c.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        var listIds = lists.Select(l => l.Id).ToList();
        var items = listIds.Count == 0
            ? []
            : await db.TaskChecklistItems.AsNoTracking().Where(i => listIds.Contains(i.ChecklistId)).OrderBy(i => i.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        var byList = items.GroupBy(i => i.ChecklistId).ToDictionary(g => g.Key, g => g.ToList());
        var checklistPayload = lists.Select(l => new TaskTemplateChecklistPayload(
            l.Title,
            (byList.GetValueOrDefault(l.Id) ?? []).Select(i => new TaskTemplateChecklistItemPayload(i.Title, i.IsRequired)).ToList())).ToList();

        IReadOnlyList<TaskReminderDto>? reminderPayload = null;
        var rems = await db.TaskReminders.AsNoTracking().Where(r => r.TaskId == task.Id).OrderBy(r => r.MinutesBefore).ToListAsync(ct).ConfigureAwait(false);
        if (rems.Count > 0)
        {
            reminderPayload = rems.Select(r => new TaskReminderDto(r.MinutesBefore, r.InApp, r.Email)).ToList();
        }

        return new TaskTemplatePayload(
            task.Title,
            task.Notes,
            task.Priority.ToString(),
            task.OriginalEstimateMinutes,
            task.RemainingEstimateMinutes,
            task.BlockCompleteWhenOpenChildren,
            task.BlockCompleteWhenMandatoryIncomplete,
            null,
            null,
            checklistPayload,
            reminderPayload,
            task.PrimaryCategoryId,
            task.Visibility.ToString());
    }

    private static TaskTemplateDetailDto ToDetail(TaskTemplate row, string spaceKey) => new(
        row.Id,
        spaceKey,
        row.Name,
        row.Description,
        Deserialize(row.PayloadJson),
        row.CreatedAt,
        row.UpdatedAt);

    private async Task<TaskTemplatePayload> ValidatePayloadAsync(TaskTemplatePayload? payload, CancellationToken ct)
    {
        payload ??= new TaskTemplatePayload(null, null, null, null, null, null, null, null, null, null, null, null, null);
        if (payload.Checklists is { Count: > MaxChecklists })
        {
            throw new DomainException("task.template_invalid", $"At most {MaxChecklists} checklists per template.");
        }

        if (payload.Checklists is not null)
        {
            foreach (var list in payload.Checklists)
            {
                if (list.Items.Count > MaxItemsPerChecklist)
                {
                    throw new DomainException("task.template_invalid", $"At most {MaxItemsPerChecklist} items per checklist.");
                }
            }
        }

        if (payload.Reminders is { Count: > TaskReminder.MaxPerTask })
        {
            throw new DomainException("task.template_invalid", $"At most {TaskReminder.MaxPerTask} reminders per template.");
        }

        if (payload.PrimaryCategoryId is { } catId
            && await categoryAssignment.ValidateCategoryForTaskAsync(catId, ct).ConfigureAwait(false) is { } catErr)
        {
            throw new DomainException(catErr.Code, catErr.Message);
        }

        if (!string.IsNullOrWhiteSpace(payload.Visibility)
            && !Enum.TryParse<WorkTaskVisibility>(payload.Visibility, true, out _))
        {
            throw new DomainException("task.visibility_invalid", "Task visibility is not valid.");
        }

        return payload;
    }

    private static string Serialize(TaskTemplatePayload payload) => JsonSerializer.Serialize(payload, JsonOpts);

    private static TaskTemplatePayload Deserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<TaskTemplatePayload>(json, JsonOpts) ?? new TaskTemplatePayload(null, null, null, null, null, null, null, null, null, null, null, null, null);
        }
        catch (JsonException)
        {
            throw new DomainException("task.template_invalid", "Template payload is not valid.");
        }
    }

    private static DateOnly? ParseDate(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : DateOnly.Parse(raw.Trim(), CultureInfo.InvariantCulture);
}