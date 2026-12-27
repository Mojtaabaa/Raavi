using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Features;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Application;
using Raavi.Wiki.Editor;
using Raavi.Wiki.Security;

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
            Guid? category,
            bool? archived,
            Guid? after,
            int? limit,
            TaskService svc,
            CancellationToken ct) =>
        {
            var page = await svc.ListAsync(
                key, status, assignee, ct, includeArchived: archived == true, after: after, limit: limit, categoryId: category).ConfigureAwait(false);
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
            Guid? category,
            string? priority,
            DateOnly? dueBefore,
            DateOnly? dueAfter,
            string? q,
            bool? archived,
            TaskService svc,
            CancellationToken ct) =>
            (await svc.GetBoardAsync(key, status, assignee, priority, dueBefore, dueAfter, q, ct, includeArchived: archived == true, categoryId: category).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/tasks/board/columns/{statusId:guid}", async (
            string key,
            Guid statusId,
            Guid? cursor,
            string? status,
            Guid? assignee,
            Guid? category,
            string? priority,
            DateOnly? dueBefore,
            DateOnly? dueAfter,
            string? q,
            bool? archived,
            TaskService svc,
            CancellationToken ct) =>
            (await svc.GetBoardColumnPageAsync(key, statusId, cursor, status, assignee, priority, dueBefore, dueAfter, q, ct, includeArchived: archived == true, categoryId: category).ConfigureAwait(false)).ToHttp(Results.Ok));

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

        g.MapGet("/spaces/{key}/tasks/analytics", async (string key, bool? archived, Guid? category, TaskAnalyticsService svc, CancellationToken ct) =>
            (await svc.GetSummaryAsync(key, ct, includeArchived: archived == true, categoryId: category).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/spaces/{key}/tasks/analytics/export", async (string key, bool? archived, Guid? category, TaskAnalyticsService svc, CancellationToken ct) =>
            (await svc.ExportJsonAsync(key, ct, includeArchived: archived == true, categoryId: category).ConfigureAwait(false)).ToHttp(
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

            var file = r.Value;
            http.Response.Headers.CacheControl = "private, max-age=300";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; sandbox";
            http.Response.Headers.ETag = $"\"{file.Sha256}\"";
            var inline = Domain.Attachment.SupportsInlineBrowserDisplay(file.MediaType);
            return inline
                ? Results.File(file.Data, file.MediaType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue('"' + file.Sha256 + '"'))
                : Results.File(file.Data, "application/octet-stream", fileDownloadName: file.FileName);
        });
        g.MapGet("/task-attachments/{id:guid}/preview", async (Guid id, TaskCollaborationService svc, HttpContext http, CancellationToken ct) =>
        {
            var r = await svc.DownloadAsync(id, ct).ConfigureAwait(false);
            if (!r.IsSuccess)
            {
                return r.Error!.ToProblem();
            }

            var file = r.Value;
            http.Response.Headers.CacheControl = "private, max-age=600";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; sandbox";
            var serveType = Domain.Attachment.GetPreviewServeType(file.MediaType);
            return Results.File(file.Data, serveType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue('"' + file.Sha256 + '"'));
        });
        g.MapGet("/task-attachments/{id:guid}/preview/office", async (Guid id, TaskCollaborationService svc, HttpContext http, CancellationToken ct) =>
        {
            var r = await svc.DownloadAsync(id, ct).ConfigureAwait(false);
            if (!r.IsSuccess)
            {
                return r.Error!.ToProblem();
            }

            var file = r.Value;
            var html = OfficeAttachmentPreview.RenderHtml(file.Data, file.FileName);
            if (!html.IsSuccess)
            {
                return html.Error!.ToProblem();
            }

            http.Response.Headers.CacheControl = "private, max-age=300";
            http.Response.Headers.ContentSecurityPolicy = OfficeAttachmentPreview.PreviewContentSecurityPolicy;
            return Results.Content(html.Value, "text/html; charset=utf-8");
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

        g.MapPost("/tasks/{id:guid}/complete", async (Guid id, TaskCommentBodyRequest body, TaskCollaborationService collab, TaskService svc, CancellationToken ct) =>
        {
            var comment = await collab.CreateCommentAsync(id, body, parentId: null, ct).ConfigureAwait(false);
            return !comment.IsSuccess
                ? comment.ToHttp()
                : (await svc.SetDoneAsync(id, true, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });
        g.MapPost("/tasks/{id:guid}/reopen", async (Guid id, TaskService svc, CancellationToken ct) => (await svc.SetDoneAsync(id, false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/archive", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.ArchiveAsync(id, restore: false, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/restore", async (Guid id, TaskService svc, CancellationToken ct) =>
            (await svc.ArchiveAsync(id, restore: true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/tasks/{id:guid}/push-microsoft-todo", async (Guid id, MicrosoftTodoService todo, CancellationToken ct) =>
            (await todo.PushTaskAsync(id, ct).ConfigureAwait(false)).ToHttp(d => Results.Ok(d)));
        g.MapPost("/tasks/{id:guid}/push-google-tasks", async (Guid id, GoogleTasksService google, CancellationToken ct) =>
            (await google.PushTaskAsync(id, ct).ConfigureAwait(false)).ToHttp(d => Results.Ok(d)));
        g.MapPost("/tasks/sync-external-todos", async (TaskExternalTodoSyncService sync, WikiAuthorizer authz, CancellationToken ct) =>
        {
            var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
            if (!principal.IsActiveMember)
            {
                return Results.Unauthorized();
            }

            var result = await sync.SyncInboundCompletionsAsync(principal.UserId, ct).ConfigureAwait(false);
            return Results.Ok(result);
        });
        g.MapDelete("/tasks/{id:guid}", async (Guid id, TaskService svc, CancellationToken ct) => (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/me/task-filter-presets", async (TaskFilterPresetService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMineAsync(ct).ConfigureAwait(false)));

        g.MapPut("/me/task-filter-presets", async (PutTaskFilterPresetRequest body, TaskFilterPresetService svc, CancellationToken ct) =>
            (await svc.PutAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapDelete("/me/task-filter-presets/{id:guid}", async (Guid id, TaskFilterPresetService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapPut("/me/task-filter-presets/merge", async (MergeTaskFilterPresetsRequest body, TaskFilterPresetService svc, CancellationToken ct) =>
            (await svc.MergeFromClientAsync(body, ct).ConfigureAwait(false)).ToHttp(v => Results.Ok(new { merged = v })));

        g.MapPost("/task-categories/resolve-assignment", async (TaskCategoryAssignmentRequest body, TaskCategoryAssignmentService svc, CancellationToken ct) =>
            (await svc.PreviewAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Ok(d)));

        g.MapGet("/task-categories/tree", async (bool? includeInactive, TaskCategoryService svc, CancellationToken ct) =>
            (await svc.GetTreeAsync(includeInactive == true, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapGet("/task-categories/{id:guid}", async (Guid id, TaskCategoryService svc, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/task-categories", async (TaskCategoryCreateRequest body, TaskCategoryService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/task-categories/{d.Id:D}", d)));

        g.MapPut("/task-categories/{id:guid}", async (Guid id, TaskCategoryUpdateRequest body, TaskCategoryService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp()
                : expected.Error!.ToProblem();
        });

        g.MapPost("/task-categories/{id:guid}/move", async (Guid id, TaskCategoryMoveRequest body, TaskCategoryService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.MoveAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp()
                : expected.Error!.ToProblem();
        });

        g.MapPost("/task-categories/{id:guid}/archive", async (Guid id, TaskCategoryService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.ArchiveAsync(id, expected.Value, ct).ConfigureAwait(false)).ToHttp()
                : expected.Error!.ToProblem();
        });

        g.MapGet("/task-security/catalog", () => Results.Ok(TaskSecurityAdminService.GetCatalog()));

        g.MapGet("/task-security/roles", async (TaskSecurityAdminService svc, CancellationToken ct) =>
            (await svc.ListCustomRolesAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/task-security/roles", async (TaskCustomRoleWriteRequest body, TaskSecurityAdminService svc, CancellationToken ct) =>
            (await svc.CreateCustomRoleAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/task-security/roles/{d.Id:D}", d)));

        g.MapPut("/task-security/roles/{id:guid}", async (Guid id, TaskCustomRoleWriteRequest body, TaskSecurityAdminService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateCustomRoleAsync(id, body, expected.Value, ct).ConfigureAwait(false)).ToHttp()
                : expected.Error!.ToProblem();
        });

        g.MapDelete("/task-security/roles/{id:guid}", async (Guid id, TaskSecurityAdminService svc, CancellationToken ct) =>
            (await svc.DeleteCustomRoleAsync(id, ct).ConfigureAwait(false)).ToHttp());

        g.MapGet("/task-security/assignments", async (TaskSecurityAdminService svc, CancellationToken ct) =>
            (await svc.ListAssignmentsAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        g.MapPost("/task-security/assignments", async (TaskRoleAssignmentWriteRequest body, TaskSecurityAdminService svc, CancellationToken ct) =>
            (await svc.AssignAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/task-security/assignments/{d.Id:D}", d)));

        g.MapDelete("/task-security/assignments/{id:guid}", async (Guid id, TaskSecurityAdminService svc, CancellationToken ct) =>
            (await svc.UnassignAsync(id, ct).ConfigureAwait(false)).ToHttp());
    }
}
