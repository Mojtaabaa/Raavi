using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

internal static class TaskAgentOperationSupport
{
    internal static Result<JsonElement> RequireObject(JsonElement raw) =>
        raw.ValueKind != JsonValueKind.Object
            ? Result<JsonElement>.Failure(new Error("agent.args_invalid", "Arguments must be an object."))
            : Result<JsonElement>.Success(raw);

    internal static Result<Guid> ParseTaskId(JsonElement raw)
    {
        if (!raw.TryGetProperty("taskId", out var idEl) || idEl.ValueKind != JsonValueKind.String || !Guid.TryParse(idEl.GetString(), out var taskId))
        {
            return Result<Guid>.Failure(new Error("agent.args_invalid", "taskId must be a UUID."));
        }

        return Result<Guid>.Success(taskId);
    }

    internal static Result<string> ParseSpaceKey(JsonElement raw)
    {
        if (!raw.TryGetProperty("spaceKey", out var sk) || sk.ValueKind != JsonValueKind.String)
        {
            return Result<string>.Failure(new Error("agent.args_invalid", "spaceKey is required."));
        }

        var key = Domain.Space.NormalizeKey(sk.GetString());
        if (key.Length is 0 or > 64)
        {
            return Result<string>.Failure(new Error("agent.args_invalid", "spaceKey is not valid."));
        }

        return Result<string>.Success(key);
    }

    internal static string? TrimTitle(JsonElement raw)
    {
        if (!raw.TryGetProperty("title", out var t) || t.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var title = (t.GetString() ?? string.Empty).Trim();
        return title.Length is 0 or > 500 ? null : title;
    }

    internal static DateOnly? ParseDate(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (el.ValueKind != JsonValueKind.String || !DateOnly.TryParse(el.GetString(), out var d))
        {
            return null;
        }

        return d;
    }

    internal static Guid? ParseOptionalUuid(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty(name, out var el) || el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return el.ValueKind == JsonValueKind.String && Guid.TryParse(el.GetString(), out var id) ? id : null;
    }

    internal static Result<TaskRequest> BuildCreateRequest(JsonElement raw)
    {
        var title = TrimTitle(raw);
        if (title is null)
        {
            return Result<TaskRequest>.Failure(new Error("agent.args_invalid", "title must be 1–500 characters."));
        }

        string? notes = null;
        if (raw.TryGetProperty("notes", out var n) && n.ValueKind == JsonValueKind.String)
        {
            notes = n.GetString();
        }

        var due = ParseDate(raw, "dueDate");
        var start = ParseDate(raw, "startDate");
        var assigneeId = ParseOptionalUuid(raw, "assigneeId");
        var contentId = ParseOptionalUuid(raw, "contentId");
        var parentTaskId = ParseOptionalUuid(raw, "parentTaskId");
        string? priority = raw.TryGetProperty("priority", out var pr) && pr.ValueKind == JsonValueKind.String ? pr.GetString() : null;
        int? original = null;
        int? remaining = null;
        if (raw.TryGetProperty("originalEstimateMinutes", out var oe) && oe.TryGetInt32(out var oi))
        {
            original = oi;
        }

        if (raw.TryGetProperty("remainingEstimateMinutes", out var re) && re.TryGetInt32(out var ri))
        {
            remaining = ri;
        }

        byte? progress = null;
        if (raw.TryGetProperty("progressPercent", out var pp) && pp.TryGetByte(out var pb))
        {
            progress = pb;
        }

        IReadOnlyList<TaskAssigneeWrite>? assignees = null;
        if (raw.TryGetProperty("assignees", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            assignees = ParseAssigneeWrites(arr);
            if (assignees is null)
            {
                return Result<TaskRequest>.Failure(new Error("agent.args_invalid", "assignees must be an array of { userId, role?, isPrimary? }."));
            }
        }

        var primaryCategoryId = ParseOptionalUuid(raw, "primaryCategoryId");
        return Result<TaskRequest>.Success(new TaskRequest(
            title,
            notes,
            assigneeId,
            due,
            contentId,
            priority,
            start,
            parentTaskId,
            original,
            remaining,
            progress,
            null,
            null,
            assignees,
            PrimaryCategoryId: primaryCategoryId,
            SetPrimaryCategory: primaryCategoryId is not null));
    }

    internal static IReadOnlyList<TaskAssigneeWrite>? ParseAssigneeWrites(JsonElement arr)
    {
        var list = new List<TaskAssigneeWrite>();
        foreach (var el in arr.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            Guid? uid = ParseOptionalUuid(el, "userId");
            if (uid is null)
            {
                return null;
            }

            string? role = el.TryGetProperty("role", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;
            bool? primary = null;
            if (el.TryGetProperty("isPrimary", out var ip) && ip.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                primary = ip.GetBoolean();
            }

            list.Add(new TaskAssigneeWrite(uid, role, primary));
        }

        return list;
    }

    internal static TaskRequest MergeForUpdate(TaskDto current, JsonElement raw)
    {
        var title = TrimTitle(raw) ?? current.Title;
        var notes = raw.TryGetProperty("notes", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : current.Notes;
        var due = raw.TryGetProperty("dueDate", out _) ? ParseDate(raw, "dueDate") : (current.DueDate is { } ds && DateOnly.TryParse(ds, out var dd) ? dd : (DateOnly?)null);
        var start = raw.TryGetProperty("startDate", out _) ? ParseDate(raw, "startDate") : (current.StartDate is { } ss && DateOnly.TryParse(ss, out var sd) ? sd : (DateOnly?)null);
        var assigneeId = raw.TryGetProperty("assigneeId", out _) ? ParseOptionalUuid(raw, "assigneeId") : current.AssigneeId;
        var contentId = raw.TryGetProperty("contentId", out _) ? ParseOptionalUuid(raw, "contentId") : current.ContentId;
        var parentTaskId = raw.TryGetProperty("parentTaskId", out _) ? ParseOptionalUuid(raw, "parentTaskId") : current.ParentTaskId;
        string? priority = raw.TryGetProperty("priority", out var pr) && pr.ValueKind == JsonValueKind.String ? pr.GetString() : current.Priority;
        int? original = raw.TryGetProperty("originalEstimateMinutes", out var oe) && oe.TryGetInt32(out var oi) ? oi : current.OriginalEstimateMinutes;
        int? remaining = raw.TryGetProperty("remainingEstimateMinutes", out var re) && re.TryGetInt32(out var ri) ? ri : current.RemainingEstimateMinutes;
        byte? progress = raw.TryGetProperty("progressPercent", out var pp) && pp.TryGetByte(out var pb) ? pb : current.ProgressPercent;
        IReadOnlyList<TaskAssigneeWrite>? assignees = null;
        if (raw.TryGetProperty("assignees", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            assignees = ParseAssigneeWrites(arr);
        }

        return new TaskRequest(title, notes, assigneeId, due, contentId, priority, start, parentTaskId, original, remaining, progress, null, null, assignees);
    }

    internal static JsonElement CommentBodyFromText(string text)
    {
        var doc = RaaviDocument.FromPlainText(text.Trim());
        return JsonDocument.Parse(doc.Json).RootElement;
    }

    internal static JsonElement SerializeAssignees(IEnumerable<TaskAssigneeDto> rows) =>
        JsonSerializer.SerializeToElement(rows.Select(a => new { userId = a.UserId, name = a.Name, role = a.Role, isPrimary = a.IsPrimary }));

    internal static TaskRequest BaseFromTask(TaskDto current, Guid? assigneeId, IReadOnlyList<TaskAssigneeWrite>? assignees)
    {
        DateOnly? due = current.DueDate is { } ds && DateOnly.TryParse(ds, out var dd) ? dd : null;
        DateOnly? start = current.StartDate is { } ss && DateOnly.TryParse(ss, out var sd) ? sd : null;
        return new TaskRequest(
            current.Title,
            current.Notes,
            assigneeId,
            due,
            current.ContentId,
            current.Priority,
            start,
            current.ParentTaskId,
            current.OriginalEstimateMinutes,
            current.RemainingEstimateMinutes,
            current.ProgressPercent,
            current.BlockCompleteWhenOpenChildren,
            current.BlockCompleteWhenMandatoryIncomplete,
            assignees);
    }
}