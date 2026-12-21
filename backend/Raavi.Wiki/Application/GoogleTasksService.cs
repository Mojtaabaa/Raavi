using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Raavi.Application.Common;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record GoogleTaskItem(string Id, string Title, string? Notes, string? Due, string? Status, string? WebUrl);

public sealed record GoogleTaskPushResult(string ListId, string TaskId, string? WebUrl);

/// <summary>Google Tasks list + push for the signed-in user (requires Google OAuth with tasks scope).</summary>
public sealed class GoogleTasksService(
    PersonalCalendarService personalCalendar,
    TaskService tasks,
    WikiAuthorizer authz,
    TaskExternalTodoSyncService externalSync,
    IHttpClientFactory clients,
    IOptions<GoogleCalendarOptions> googleOpts)
{
    public async Task<IReadOnlyList<GoogleTaskItem>> ListMineAsync(CancellationToken ct)
    {
        if (!googleOpts.Value.Enabled)
        {
            return [];
        }

        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return [];
        }

        await externalSync.SyncInboundCompletionsAsync(principal.UserId, ct).ConfigureAwait(false);

        var token = await personalCalendar.GetValidAccessTokenAsync(principal.UserId, "google", ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return [];
        }

        try
        {
            var client = clients.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client.Timeout = TimeSpan.FromSeconds(15);

            using var listsResp = await client.GetAsync("https://tasks.googleapis.com/tasks/v1/users/@me/lists?maxResults=20", ct).ConfigureAwait(false);
            if (!listsResp.IsSuccessStatusCode)
            {
                return [];
            }

            await using var listsStream = await listsResp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var listsDoc = await JsonDocument.ParseAsync(listsStream, cancellationToken: ct).ConfigureAwait(false);
            if (!listsDoc.RootElement.TryGetProperty("items", out var listItems) || listItems.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<GoogleTaskItem>();
            foreach (var list in listItems.EnumerateArray())
            {
                if (!list.TryGetProperty("id", out var listIdEl))
                {
                    continue;
                }

                var listId = listIdEl.GetString();
                if (string.IsNullOrEmpty(listId))
                {
                    continue;
                }

                var url = $"https://tasks.googleapis.com/tasks/v1/lists/{Uri.EscapeDataString(listId)}/tasks?showCompleted=false&maxResults=50";
                using var tasksResp = await client.GetAsync(url, ct).ConfigureAwait(false);
                if (!tasksResp.IsSuccessStatusCode)
                {
                    continue;
                }

                await using var tasksStream = await tasksResp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var tasksDoc = await JsonDocument.ParseAsync(tasksStream, cancellationToken: ct).ConfigureAwait(false);
                if (!tasksDoc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var item in items.EnumerateArray())
                {
                    var id = item.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    var title = item.TryGetProperty("title", out var tEl) ? tEl.GetString() : null;
                    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(title))
                    {
                        continue;
                    }

                    var notes = item.TryGetProperty("notes", out var nEl) ? nEl.GetString() : null;
                    var due = item.TryGetProperty("due", out var dEl) ? dEl.GetString() : null;
                    var status = item.TryGetProperty("status", out var sEl) ? sEl.GetString() : null;
                    var web = item.TryGetProperty("webViewLink", out var wEl) ? wEl.GetString() : null;
                    result.Add(new GoogleTaskItem(id, title, notes, due, status, web));
                    if (result.Count >= 100)
                    {
                        return result;
                    }
                }
            }

            return result;
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return [];
        }
    }

    public async Task<Result<GoogleTaskPushResult>> PushTaskAsync(Guid taskId, CancellationToken ct)
    {
        if (!googleOpts.Value.Enabled)
        {
            return Result<GoogleTaskPushResult>.Failure(new Error("calendar.google_disabled", "Google integration is not configured.", ErrorKind.Validation));
        }

        var loaded = await tasks.GetAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<GoogleTaskPushResult>.Failure(loaded.Error!);
        }

        var token = await GetTokenAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return Result<GoogleTaskPushResult>.Failure(new Error("google_tasks.not_connected", "Connect Google in calendar settings first.", ErrorKind.Validation));
        }

        var listId = await GetDefaultListIdAsync(token, ct).ConfigureAwait(false);
        if (listId is null)
        {
            return Result<GoogleTaskPushResult>.Failure(new Error("google_tasks.list_unavailable", "Could not read your Google task lists.", ErrorKind.Validation));
        }

        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return Result<GoogleTaskPushResult>.Failure(new Error("google_tasks.push_failed", "Not signed in.", ErrorKind.Validation));
        }

        var dto = loaded.Value!;
        var body = new Dictionary<string, object?> { ["title"] = dto.Title };
        if (!string.IsNullOrWhiteSpace(dto.Notes))
        {
            body["notes"] = dto.Notes;
        }

        if (!string.IsNullOrWhiteSpace(dto.DueDate) && DateOnly.TryParse(dto.DueDate, CultureInfo.InvariantCulture, out var due))
        {
            body["due"] = due.ToDateTime(TimeOnly.MinValue).ToString("yyyy-MM-dd'T'00:00:00.000'Z'", CultureInfo.InvariantCulture);
        }

        var existing = await externalSync.FindLinkAsync(taskId, principal.UserId, "google", ct).ConfigureAwait(false);
        try
        {
            var client = clients.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            HttpResponseMessage resp;
            if (existing is not null)
            {
                using var patch = new HttpRequestMessage(
                    HttpMethod.Patch,
                    $"https://tasks.googleapis.com/tasks/v1/lists/{Uri.EscapeDataString(existing.ExternalListId)}/tasks/{Uri.EscapeDataString(existing.ExternalTaskId)}")
                {
                    Content = content,
                };
                resp = await client.SendAsync(patch, ct).ConfigureAwait(false);
                listId = existing.ExternalListId;
            }
            else
            {
                resp = await client.PostAsync(
                    $"https://tasks.googleapis.com/tasks/v1/lists/{Uri.EscapeDataString(listId)}/tasks",
                    content,
                    ct).ConfigureAwait(false);
            }

            using (resp)
            {
            if (!resp.IsSuccessStatusCode)
            {
                return Result<GoogleTaskPushResult>.Failure(new Error("google_tasks.push_failed", "Failed to create a Google Task.", ErrorKind.Validation));
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var id = existing?.ExternalTaskId ?? (doc.RootElement.TryGetProperty("id", out var idEl) ? idEl.GetString() : null);
            if (string.IsNullOrEmpty(id))
            {
                return Result<GoogleTaskPushResult>.Failure(new Error("google_tasks.push_failed", "Google did not return a task id.", ErrorKind.Validation));
            }

            var web = doc.RootElement.TryGetProperty("webViewLink", out var wEl) ? wEl.GetString() : existing?.WebUrl;
            await externalSync.SaveLinkAsync(taskId, principal.UserId, "google", listId, id, web, ct).ConfigureAwait(false);
            return Result<GoogleTaskPushResult>.Success(new GoogleTaskPushResult(listId, id, web));
            }
        }
        catch (HttpRequestException)
        {
            return Result<GoogleTaskPushResult>.Failure(new Error("google_tasks.push_failed", "Failed to reach Google Tasks.", ErrorKind.Validation));
        }
    }

    private async Task<string?> GetTokenAsync(CancellationToken ct)
    {
        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return null;
        }

        return await personalCalendar.GetValidAccessTokenAsync(principal.UserId, "google", ct).ConfigureAwait(false);
    }

    private async Task<string?> GetDefaultListIdAsync(string token, CancellationToken ct)
    {
        var client = clients.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await client.GetAsync("https://tasks.googleapis.com/tasks/v1/users/@me/lists?maxResults=1", ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        if (!doc.RootElement.TryGetProperty("items", out var arr) || arr.GetArrayLength() == 0)
        {
            return null;
        }

        return arr[0].TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
    }
}