using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Features;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;

namespace Raavi.Wiki.Api;

/// <summary>Space tasks and "My tasks" (docs/api/WIKI_API.md §Tasks). Tenant host only.</summary>
public static class TaskEndpoints
{
    public static void MapTaskEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser).RequireRaaviFeature(RaaviFeatures.Tasks);

        g.MapGet("/spaces/{key}/tasks", async (
            string key,
            string? status,
            Guid? assignee,
            bool? archived,
            Guid? after,
            int? limit,
            TaskService svc,
            CancellationToken ct) =>
        {
            var page = await svc.ListAsync(
                key, status, assignee, ct, includeArchived: archived == true, after: after, limit: limit).ConfigureAwait(false);
            if (!page.IsSuccess)
            {
                return page.Error!.ToProblem();
            }

            if (after is not null || limit is not null)
            {
                return Results.Ok(page.Value);
            }

            return Results.Ok(page.Value!.Items);
        });

        g.MapGet("/spaces/{key}/tasks/inbox", async (
            string key,
            string? status,
            string? sourceKind,
            bool? archived,
            TaskInboxService svc,
            CancellationToken ct) =>
            (await svc.ListSpaceAsync(key, status, sourceKind, ct, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/tasks/board", async (
            string key,
            string? status,
            Guid? assignee,
            string? priority,
            DateOnly? dueBefore,
            DateOnly? dueAfter,
            string? q,
            bool? archived,
            TaskService svc,
            CancellationToken ct) =>
            (await svc.GetBoardAsync(key, status, assignee, priority, dueBefore, dueAfter, q, ct, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/tasks/timeline", async (
            string key,
            DateOnly from,
            DateOnly to,
            string? status,
            Guid? root,
            bool? archived,
            TaskTimelineService svc,
            CancellationToken ct) =>
            (await svc.GetAsync(key, from, to, status, ct, rootTaskId: root, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/workload", async (
            string key,
            DateOnly from,
            DateOnly to,
            string? bucket,
            Guid[]? userIds,
            bool? archived,
            TaskWorkloadService svc,
            CancellationToken ct) =>
            (await svc.GetAsync(key, from, to, bucket ?? "week", ct, userIds, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/allocations", async (Guid id, TaskAllocationService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/tasks/{id:guid}/allocations", async (
            Guid id,
            TaskEstimateAllocationWrite[] body,
            TaskAllocationService svc,
            HttpContext http,
            CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.ReplaceAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok)
                : expected.Error!.ToProblem();
        });

        g.MapGet("/tasks/{id:guid}/reminders", async (Guid id, TaskReminderService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/tasks/{id:guid}/reminders", async (Guid id, TaskRemindersRequest body, TaskReminderService svc, CancellationToken ct) =>
            (await svc.ReplaceAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/recurrence", async (Guid id, TaskRecurrenceService svc, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/tasks/{id:guid}/recurrence", async (Guid id, TaskRecurrenceRequest body, TaskRecurrenceService svc, CancellationToken ct) =>
            (await svc.UpsertAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/tasks/{id:guid}/recurrence", async (Guid id, TaskRecurrenceService svc, CancellationToken ct) =>
            (await svc.RemoveAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/tasks/{id:guid}/recurrence/instances", async (Guid id, TaskRecurrenceService svc, CancellationToken ct) =>
            (await svc.ListInstancesAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/dependencies", async (Guid id, TaskDependencyService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/tasks/{id:guid}/dependencies", async (Guid id, TaskDependencyRequest body, TaskDependencyService svc, CancellationToken ct) =>
            (await svc.AddAsync(id, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/task-dependencies/{d.Id}", d)));

        g.MapDelete("/task-dependencies/{id:guid}", async (Guid id, TaskDependencyService svc, CancellationToken ct) =>
            (await svc.RemoveAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/tasks/{id:guid}/content-links", async (Guid id, TaskContentLinkService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/tasks/{id:guid}/content-links", async (Guid id, TaskContentLinkRequest body, TaskContentLinkService svc, CancellationToken ct) =>
            (await svc.AddAsync(id, body, ct).ConfigureAwait(false)).ToHttp(l => Results.Created($"/api/v1/task-content-links/{l.Id}", l)));

        g.MapPost("/tasks/{id:guid}/content-links/{linkId:guid}/make-primary", async (
            Guid id,
            Guid linkId,
            TaskContentLinkService svc,
            HttpContext http,
            CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.MakePrimaryAsync(id, linkId, expected.Value, ct).ConfigureAwait(false)).ToHttp(t => ETags.OkWithETag(http, t, t.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapDelete("/task-content-links/{id:guid}", async (Guid id, TaskContentLinkService svc, CancellationToken ct) =>
            (await svc.RemoveAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPost("/spaces/{key}/tasks/bulk", async (string key, TaskBulkRequest body, TaskBulkService svc, CancellationToken ct) =>
            (await svc.RunAsync(key, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/tasks", async (string key, TaskRequest body, TaskService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(t =>
            {
                ETags.Set(http.Response, t.Revision);
                return Results.Created($"/api/v1/tasks/{t.Id}", t);
            }));

        g.MapGet("/spaces/{key}/task-templates", async (string key, TaskTemplateService svc, CancellationToken ct) =>
            (await svc.ListAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/spaces/{key}/task-templates", async (string key, TaskTemplateWrite body, TaskTemplateService svc, CancellationToken ct) =>
            (await svc.CreateAsync(key, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/task-templates/{d.Id}", d)));

        g.MapPost("/spaces/{key}/tasks/from-template/{templateId:guid}", async (string key, Guid templateId, TaskFromTemplateRequest? body, TaskTemplateService svc, HttpContext http, CancellationToken ct) =>
            (await svc.CreateFromTemplateAsync(key, templateId, body, ct).ConfigureAwait(false)).ToHttp(t =>
            {
                ETags.Set(http.Response, t.Revision);
                return Results.Created($"/api/v1/tasks/{t.Id}", t);
            }));

        g.MapGet("/task-templates/{id:guid}", async (Guid id, TaskTemplateService svc, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/task-templates/{id:guid}", async (Guid id, TaskTemplateWrite body, TaskTemplateService svc, CancellationToken ct) =>
            (await svc.UpdateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/task-templates/{id:guid}", async (Guid id, TaskTemplateService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPost("/tasks/{id:guid}/save-as-template", async (Guid id, TaskTemplateSaveRequest body, TaskTemplateService svc, CancellationToken ct) =>
            (await svc.SaveFromTaskAsync(id, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/task-templates/{d.Id}", d)));

        g.MapGet("/spaces/{key}/tasks/export", async (string key, TaskService svc, CancellationToken ct) =>
            (await svc.ExportCsvAsync(key, ct).ConfigureAwait(false)).ToHttp(e => Results.File(e.Data, "text/csv; charset=utf-8", e.FileName)));

        g.MapGet("/spaces/{key}/tasks/analytics", async (string key, bool? archived, TaskAnalyticsService svc, CancellationToken ct) =>
            (await svc.GetSummaryAsync(key, ct, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/tasks/analytics/export", async (string key, bool? archived, TaskAnalyticsService svc, CancellationToken ct) =>
            (await svc.ExportJsonAsync(key, ct, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(
                e => Results.File(e.Data, "application/json; charset=utf-8", e.FileName)));

        g.MapGet("/tasks/mine", async (string? status, TaskService svc, CancellationToken ct) => Results.Ok(await svc.MineAsync(status, ct).ConfigureAwait(false)));

        g.MapGet("/tasks/mine/inbox", async (string? status, string? sourceKind, TaskInboxService svc, CancellationToken ct) =>
            (await svc.MineAsync(status, sourceKind, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/content/{id:guid}/tasks", async (Guid id, string? status, bool? archived, TaskService svc, CancellationToken ct) =>
            (await svc.ListForContentAsync(id, status, ct, includeArchived: archived == true).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}", async (Guid id, TaskService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(t => ETags.OkWithETag(http, t, t.Revision)));

        g.MapGet("/tasks/{id:guid}/assignees", async (Guid id, bool? history, TaskService svc, CancellationToken ct) =>
            (await svc.ListAssigneesAsync(id, includeRemoved: history == true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/children", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.ListChildrenAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/promote", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.PromoteAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/checklists", async (Guid id, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/checklists", async (Guid id, TaskChecklistWrite body, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.CreateChecklistAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/task-checklists/{id:guid}", async (Guid id, TaskChecklistWrite body, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.UpdateChecklistAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapDelete("/task-checklists/{id:guid}", async (Guid id, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.DeleteChecklistAsync(id, ct).ConfigureAwait(false)).ToHttp());
        g.MapPost("/task-checklists/{id:guid}/items", async (Guid id, TaskChecklistItemWrite body, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.AddItemAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/task-checklist-items/{id:guid}", async (Guid id, TaskChecklistItemWrite body, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.UpdateItemAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapDelete("/task-checklist-items/{id:guid}", async (Guid id, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.DeleteItemAsync(id, ct).ConfigureAwait(false)).ToHttp());
        g.MapPut("/task-checklists/{id:guid}/reorder", async (Guid id, Guid[] orderedIds, TaskChecklistService svc, CancellationToken ct) =>
            (await svc.ReorderItemsAsync(id, orderedIds ?? [], ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/tasks/{id:guid}/comments", async (Guid id, int? skip, int? take, string? sort, bool? includeDeleted, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.ListCommentsAsync(id, skip, take, sort, includeDeleted == true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/comments", async (Guid id, TaskCommentBodyRequest body, Guid? parentId, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.CreateCommentAsync(id, body, parentId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/task-comments/{id:guid}", async (Guid id, TaskCommentBodyRequest body, TaskCollaborationService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.EditCommentAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(c => ETags.OkWithETag(http, c, c.Revision))
                : expected.Error!.ToProblem();
        });
        g.MapDelete("/task-comments/{id:guid}", async (Guid id, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.DeleteCommentAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/tasks/{id:guid}/attachments", async (Guid id, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.ListAttachmentsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/attachments", async (Guid id, Guid? commentId, IFormFile file, TaskCollaborationService svc, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            return (await svc.UploadAsync(id, commentId, file.FileName, stream, file.Length, ct).ConfigureAwait(false))
                .ToHttp(a => Results.Created($"/api/v1/task-attachments/{a.Id}", a));
        }).DisableAntiforgery();
        g.MapGet("/task-attachments/{id:guid}", async (Guid id, TaskCollaborationService svc, HttpContext http, CancellationToken ct) =>
        {
            var r = await svc.DownloadAsync(id, ct).ConfigureAwait(false);
            if (!r.IsSuccess)
            {
                return r.Error!.ToProblem();
            }

            var a = r.Value;
            http.Response.Headers.ETag = $"\"{a.Sha256}\"";
            return Results.File(a.Data, a.MediaType, a.FileName);
        });
        g.MapDelete("/task-attachments/{id:guid}", async (Guid id, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.DeleteAttachmentAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/tasks/{id:guid}/watchers", async (Guid id, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.ListWatchersAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/tasks/{id:guid}/watch", async (Guid id, TaskWatchRequest body, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.SetWatchAsync(id, body.Watching, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/watchers", async (Guid id, TaskAddWatcherRequest body, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.AddWatcherAsync(id, body.UserId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/activity", async (Guid id, int? limit, TaskCollaborationService svc, CancellationToken ct) =>
            (await svc.ListActivityAsync(id, limit, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/time", async (Guid id, Guid? userId, DateOnly? from, DateOnly? to, TaskTimeService svc, CancellationToken ct) =>
            (await svc.ListAsync(id, userId, from, to, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/time", async (Guid id, TaskTimeWrite body, TaskTimeService svc, CancellationToken ct) =>
            (await svc.CreateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/task-time/{id:guid}", async (Guid id, TaskTimeWrite body, TaskTimeService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(e => ETags.OkWithETag(http, e, e.Revision))
                : expected.Error!.ToProblem();
        });
        g.MapDelete("/task-time/{id:guid}", async (Guid id, TaskTimeService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPut("/tasks/{id:guid}", async (Guid id, TaskRequest body, TaskService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(t => ETags.OkWithETag(http, t, t.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapGet("/spaces/{key}/task-workflows/default", async (string key, TaskWorkflowService svc, CancellationToken ct) =>
        {
            var dto = await svc.GetDefaultForSpaceAsync(key, ct).ConfigureAwait(false);
            return dto is null ? Results.NotFound() : Results.Ok(dto);
        });

        g.MapGet("/spaces/{key}/task-workflows", async (string key, TaskWorkflowAdminService svc, CancellationToken ct) =>
            (await svc.GetForSpaceAsync(key, ct).ConfigureAwait(false)).ToHttp(d => Results.Ok(new[] { d })));

        g.MapGet("/task-workflows/{id:guid}", async (Guid id, TaskWorkflowAdminService svc, CancellationToken ct) =>
            (await svc.GetByIdAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPut("/task-workflows/{id:guid}", async (Guid id, TaskWorkflowDraftDocument body, TaskWorkflowAdminService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.PutDraftAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapPost("/task-workflows/{id:guid}/publish", async (Guid id, TaskWorkflowAdminService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.PublishAsync(id, expected.Value, ct).ConfigureAwait(false)).ToHttp(Results.Ok)
                : expected.Error!.ToProblem();
        });

        g.MapGet("/task-workflows/{id:guid}/versions", async (Guid id, TaskWorkflowAdminService svc, CancellationToken ct) =>
            (await svc.ListVersionsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/task-workflows/{id:guid}/versions/{version:int}", async (Guid id, int version, TaskWorkflowAdminService svc, CancellationToken ct) =>
            (await svc.GetVersionAsync(id, version, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/task-workflows/{id:guid}/enable", async (Guid id, TaskWorkflowAdminService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.SetEnabledAsync(id, expected.Value, enabled: true, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapPost("/task-workflows/{id:guid}/disable", async (Guid id, TaskWorkflowAdminService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.SetEnabledAsync(id, expected.Value, enabled: false, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });

        g.MapPost("/spaces/{key}/task-workflows/migrate-tasks", async (string key, TaskWorkflowAdminService svc, CancellationToken ct) =>
            (await svc.MigrateTasksToLatestAsync(key, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/tasks/{id:guid}/transitions", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.ListTransitionsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/tasks/{id:guid}/transitions", async (Guid id, TaskTransitionRequest body, TaskService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.TransitionAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp()
                : expected.Error!.ToProblem();
        });

        g.MapPost("/tasks/{id:guid}/complete", async (Guid id, TaskService svc, CancellationToken ct) => (await svc.SetDoneAsync(id, true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/reopen", async (Guid id, TaskService svc, CancellationToken ct) => (await svc.SetDoneAsync(id, false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/archive", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.ArchiveAsync(id, restore: false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/restore", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.ArchiveAsync(id, restore: true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapDelete("/tasks/{id:guid}", async (Guid id, TaskService svc, CancellationToken ct) => (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/me/task-filter-presets", async (TaskFilterPresetService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPut("/me/task-filter-presets", async (PutTaskFilterPresetRequest body, TaskFilterPresetService svc, CancellationToken ct) =>
            (await svc.PutAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/me/task-filter-presets/{id:guid}", async (Guid id, TaskFilterPresetService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPut("/me/task-filter-presets/merge", async (MergeTaskFilterPresetsRequest body, TaskFilterPresetService svc, CancellationToken ct) =>
            (await svc.MergeFromClientAsync(body, ct).ConfigureAwait(false)).ToHttp(v => Results.Ok(new { merged = v })));
    }
}
