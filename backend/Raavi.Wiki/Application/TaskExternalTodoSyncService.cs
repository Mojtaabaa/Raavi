using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record ExternalTodoInboundSyncResult(int LinksChecked, int RaaviTasksUpdated);

/// <summary>Persists external todo links and completes them when Raavi tasks are done.</summary>
public sealed class TaskExternalTodoSyncService(
    WikiDbContext db,
    PersonalCalendarService personalCalendar,
    IHttpClientFactory clients,
    IOptions<OutlookCalendarOptions> outlookOpts,
    IOptions<GoogleCalendarOptions> googleOpts,
    IClock clock,
    IServiceProvider services,
    WikiActor actor)
{
    private const string GraphRoot = "https://graph.microsoft.com/v1.0";

    public async Task SaveLinkAsync(
        Guid taskId,
        Guid userId,
        string provider,
        string listId,
        string externalTaskId,
        string? webUrl,
        CancellationToken ct)
    {
        var now = clock.UtcNow;
        provider = TaskExternalTodoLink.NormalizeProvider(provider);
        var existing = await db.TaskExternalTodoLinks
            .FirstOrDefaultAsync(l => l.TaskId == taskId && l.UserId == userId && l.Provider == provider, ct)
            .ConfigureAwait(false);
        if (existing is null)
        {
            db.TaskExternalTodoLinks.Add(TaskExternalTodoLink.Create(taskId, userId, provider, listId, externalTaskId, webUrl, now));
        }
        else
        {
            existing.ReplaceExternal(listId, externalTaskId, webUrl, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    public async Task CompleteExternalForTaskAsync(Guid taskId, CancellationToken ct)
    {
        var links = await db.TaskExternalTodoLinks.AsNoTracking()
            .Where(l => l.TaskId == taskId)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var link in links)
        {
            try
            {
                if (link.Provider == "microsoft" && outlookOpts.Value.Enabled)
                {
                    await CompleteMicrosoftAsync(link, ct).ConfigureAwait(false);
                }
                else if (link.Provider == "google" && googleOpts.Value.Enabled)
                {
                    await CompleteGoogleAsync(link, ct).ConfigureAwait(false);
                }
            }
            catch (HttpRequestException)
            {
                // Best-effort; Raavi task state remains source of truth.
            }
        }
    }

    private async Task CompleteMicrosoftAsync(TaskExternalTodoLink link, CancellationToken ct)
    {
        var token = await personalCalendar.GetValidAccessTokenAsync(link.UserId, "outlook", ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var client = clients.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await PatchJsonAsync(
            client,
            $"{GraphRoot}/me/todo/lists/{Uri.EscapeDataString(link.ExternalListId)}/tasks/{Uri.EscapeDataString(link.ExternalTaskId)}",
            "{\"status\":\"completed\"}",
            ct).ConfigureAwait(false);
        if (resp.IsSuccessStatusCode)
        {
            var row = await db.TaskExternalTodoLinks.FirstOrDefaultAsync(l => l.Id == link.Id, ct).ConfigureAwait(false);
            row?.TouchSync(clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        else if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            await RemoveStaleLinkAsync(link.Id, ct).ConfigureAwait(false);
        }
    }

    private async Task CompleteGoogleAsync(TaskExternalTodoLink link, CancellationToken ct)
    {
        var token = await personalCalendar.GetValidAccessTokenAsync(link.UserId, "google", ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var client = clients.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await PatchJsonAsync(
            client,
            $"https://tasks.googleapis.com/tasks/v1/lists/{Uri.EscapeDataString(link.ExternalListId)}/tasks/{Uri.EscapeDataString(link.ExternalTaskId)}",
            "{\"status\":\"completed\"}",
            ct).ConfigureAwait(false);
        if (resp.IsSuccessStatusCode)
        {
            var row = await db.TaskExternalTodoLinks.FirstOrDefaultAsync(l => l.Id == link.Id, ct).ConfigureAwait(false);
            row?.TouchSync(clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        else if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            await RemoveStaleLinkAsync(link.Id, ct).ConfigureAwait(false);
        }
    }

    /// <summary>When Microsoft To Do / Google mark a linked item done, complete the Raavi task (best-effort).</summary>
    public async Task<ExternalTodoInboundSyncResult> SyncInboundCompletionsAsync(Guid userId, CancellationToken ct)
    {
        actor.ActAs(userId);
        var links = await db.TaskExternalTodoLinks.AsNoTracking()
            .Where(l => l.UserId == userId)
            .ToListAsync(ct).ConfigureAwait(false);
        if (links.Count == 0)
        {
            return new ExternalTodoInboundSyncResult(0, 0);
        }

        var changed = 0;
        foreach (var link in links)
        {
            try
            {
                var externalDone = await IsExternalCompletedAsync(link, ct).ConfigureAwait(false);
                if (externalDone is null)
                {
                    continue;
                }

                var task = await db.WorkTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == link.TaskId, ct).ConfigureAwait(false);
                if (task is null)
                {
                    continue;
                }

                var shouldComplete = externalDone.Value && task.Status == WorkTaskStatus.Open;
                var shouldReopen = !externalDone.Value && task.Status == WorkTaskStatus.Done;
                if (!shouldComplete && !shouldReopen)
                {
                    continue;
                }

                await using var scope = services.CreateAsyncScope();
                scope.ServiceProvider.GetRequiredService<WikiActor>().ActAs(userId);
                var tasks = scope.ServiceProvider.GetRequiredService<TaskService>();
                var result = await tasks.SetDoneAsync(link.TaskId, shouldComplete, ct).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    changed++;
                }
            }
            catch (HttpRequestException)
            {
                // skip link
            }
        }

        return new ExternalTodoInboundSyncResult(links.Count, changed);
    }

    private async Task<bool?> IsExternalCompletedAsync(TaskExternalTodoLink link, CancellationToken ct)
    {
        if (link.Provider == "microsoft" && !outlookOpts.Value.Enabled)
        {
            return null;
        }

        if (link.Provider == "google" && !googleOpts.Value.Enabled)
        {
            return null;
        }

        var token = await personalCalendar.GetValidAccessTokenAsync(
            link.UserId,
            link.Provider == "microsoft" ? "outlook" : "google",
            ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var client = clients.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        client.Timeout = TimeSpan.FromSeconds(12);
        var url = link.Provider == "microsoft"
            ? $"{GraphRoot}/me/todo/lists/{Uri.EscapeDataString(link.ExternalListId)}/tasks/{Uri.EscapeDataString(link.ExternalTaskId)}"
            : $"https://tasks.googleapis.com/tasks/v1/lists/{Uri.EscapeDataString(link.ExternalListId)}/tasks/{Uri.EscapeDataString(link.ExternalTaskId)}";
        using var resp = await client.GetAsync(url, ct).ConfigureAwait(false);
        if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            await RemoveStaleLinkAsync(link.Id, ct).ConfigureAwait(false);
            return null;
        }

        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        if (link.Provider == "microsoft")
        {
            return doc.RootElement.TryGetProperty("status", out var s)
                && string.Equals(s.GetString(), "completed", StringComparison.OrdinalIgnoreCase);
        }

        return doc.RootElement.TryGetProperty("status", out var g)
            && string.Equals(g.GetString(), "completed", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<TaskExternalTodoLink?> FindLinkAsync(Guid taskId, Guid userId, string provider, CancellationToken ct)
    {
        provider = TaskExternalTodoLink.NormalizeProvider(provider);
        return await db.TaskExternalTodoLinks.AsNoTracking()
            .FirstOrDefaultAsync(l => l.TaskId == taskId && l.UserId == userId && l.Provider == provider, ct)
            .ConfigureAwait(false);
    }

    private async Task RemoveStaleLinkAsync(Guid linkId, CancellationToken ct)
    {
        var row = await db.TaskExternalTodoLinks.FirstOrDefaultAsync(l => l.Id == linkId, ct).ConfigureAwait(false);
        if (row is null)
        {
            return;
        }

        db.TaskExternalTodoLinks.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static async Task<HttpResponseMessage> PatchJsonAsync(HttpClient client, string url, string json, CancellationToken ct)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = content };
        return await client.SendAsync(request, ct).ConfigureAwait(false);
    }
}