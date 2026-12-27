using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Raavi.Application.Common;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record MicrosoftTodoItem(string Id, string Title, string? Body, string? DueDate, string? Status, string? WebUrl);

public sealed record MicrosoftTodoPushResult(string ListId, string TaskId, string? WebUrl);

/// <summary>Microsoft To Do via Graph (delegated Outlook calendar link + Tasks.ReadWrite).</summary>
public sealed class MicrosoftTodoService(
    PersonalCalendarService personalCalendar,
    TaskService tasks,
    WikiAuthorizer authz,
    TaskExternalTodoSyncService externalSync,
    IHttpClientFactory clients,
    IOptions<OutlookCalendarOptions> outlookOpts)
{
    private const string GraphRoot = "https://graph.microsoft.com/v1.0";

    public async Task<IReadOnlyList<MicrosoftTodoItem>> ListMineAsync(CancellationToken ct)
    {
        if (!outlookOpts.Value.Enabled)
        {
            return [];
        }

        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (principal.IsActiveMember)
        {
            await externalSync.SyncInboundCompletionsAsync(principal.UserId, ct).ConfigureAwait(false);
        }

        var token = await GetTokenAsync(ct).ConfigureAwait(false);
        if (token is null)
        {
            return [];
        }

        try
        {
            var client = clients.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client.Timeout = TimeSpan.FromSeconds(15);

            using var listsResp = await client.GetAsync($"{GraphRoot}/me/todo/lists?$top=20", ct).ConfigureAwait(false);
            if (!listsResp.IsSuccessStatusCode)
            {
                return [];
            }

            await using var listsStream = await listsResp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var listsDoc = await JsonDocument.ParseAsync(listsStream, cancellationToken: ct).ConfigureAwait(false);
            if (!listsDoc.RootElement.TryGetProperty("value", out var listItems) || listItems.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<MicrosoftTodoItem>();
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

                var url = $"{GraphRoot}/me/todo/lists/{Uri.EscapeDataString(listId)}/tasks?$filter=status ne 'completed'&$top=50";
                using var tasksResp = await client.GetAsync(url, ct).ConfigureAwait(false);
                if (!tasksResp.IsSuccessStatusCode)
                {
                    continue;
                }

                await using var tasksStream = await tasksResp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var tasksDoc = await JsonDocument.ParseAsync(tasksStream, cancellationToken: ct).ConfigureAwait(false);
                if (!tasksDoc.RootElement.TryGetProperty("value", out var items) || items.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var item in items.EnumerateArray())
                {
                    var parsed = ParseItem(item);
                    if (parsed is not null)
                    {
                        result.Add(parsed);
                        if (result.Count >= 100)
                        {
                            return result;
                        }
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

    public async Task<Result<MicrosoftTodoPushResult>> PushTaskAsync(Guid taskId, CancellationToken ct)
    {
        if (!outlookOpts.Value.Enabled)
        {
            return Result<MicrosoftTodoPushResult>.Failure(new Error("calendar.outlook_disabled", "Outlook integration is not configured.", ErrorKind.Validation));
        }

        var loaded = await tasks.GetAsync(taskId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<MicrosoftTodoPushResult>.Failure(loaded.Error!);
        }

        var token = await GetTokenAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.not_connected", "Connect Microsoft Outlook in calendar settings first.", ErrorKind.Validation));
        }

        var listId = await GetDefaultListIdAsync(token, ct).ConfigureAwait(false);
        if (listId is null)
        {
            return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.list_unavailable", "Could not read your To Do lists.", ErrorKind.Validation));
        }

        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.push_failed", "Not signed in.", ErrorKind.Validation));
        }

        var dto = loaded.Value!;
        var body = new Dictionary<string, object?> { ["title"] = dto.Title };
        if (!string.IsNullOrWhiteSpace(dto.Notes))
        {
            body["body"] = new { content = dto.Notes, contentType = "text" };
        }

        if (!string.IsNullOrWhiteSpace(dto.DueDate) && DateOnly.TryParse(dto.DueDate, CultureInfo.InvariantCulture, out var due))
        {
            body["dueDateTime"] = new
            {
                dateTime = due.ToDateTime(TimeOnly.MinValue).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                timeZone = "UTC",
            };
        }

        var json = JsonSerializer.Serialize(body);
        var existing = await externalSync.FindLinkAsync(taskId, principal.UserId, "microsoft", ct).ConfigureAwait(false);
        try
        {
            var client = clients.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client.Timeout = TimeSpan.FromSeconds(15);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            HttpResponseMessage resp;
            if (existing is not null)
            {
                using var patch = new HttpRequestMessage(HttpMethod.Patch, $"{GraphRoot}/me/todo/lists/{Uri.EscapeDataString(existing.ExternalListId)}/tasks/{Uri.EscapeDataString(existing.ExternalTaskId)}") { Content = content };
                resp = await client.SendAsync(patch, ct).ConfigureAwait(false);
                listId = existing.ExternalListId;
            }
            else
            {
                resp = await client.PostAsync($"{GraphRoot}/me/todo/lists/{Uri.EscapeDataString(listId)}/tasks", content, ct).ConfigureAwait(false);
            }

            using (resp)
            {
            if (!resp.IsSuccessStatusCode)
            {
                return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.push_failed", "Failed to create a Microsoft To Do item.", ErrorKind.Validation));
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var id = existing?.ExternalTaskId ?? (doc.RootElement.TryGetProperty("id", out var idEl) ? idEl.GetString() : null);
            if (string.IsNullOrEmpty(id))
            {
                return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.push_failed", "Microsoft To Do did not return a task id.", ErrorKind.Validation));
            }

            var web = doc.RootElement.TryGetProperty("webUrl", out var wEl) ? wEl.GetString() : existing?.WebUrl;
            await externalSync.SaveLinkAsync(taskId, principal.UserId, "microsoft", listId, id, web, ct).ConfigureAwait(false);
            return Result<MicrosoftTodoPushResult>.Success(new MicrosoftTodoPushResult(listId, id, web));
            }
        }
        catch (HttpRequestException)
        {
            return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.push_failed", "Failed to reach Microsoft Graph.", ErrorKind.Validation));
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result<MicrosoftTodoPushResult>.Failure(new Error("microsoft_todo.push_failed", "Microsoft Graph request timed out.", ErrorKind.Validation));
        }
    }

    private async Task<string?> GetTokenAsync(CancellationToken ct)
    {
        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return null;
        }

        return await personalCalendar.GetValidAccessTokenAsync(principal.UserId, "outlook", ct).ConfigureAwait(false);
    }

    private async Task<string?> GetDefaultListIdAsync(string token, CancellationToken ct)
    {
        var client = clients.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await client.GetAsync($"{GraphRoot}/me/todo/lists?$top=1", ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        if (!doc.RootElement.TryGetProperty("value", out var arr) || arr.GetArrayLength() == 0)
        {
            return null;
        }

        return arr[0].TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
    }

    private static MicrosoftTodoItem? ParseItem(JsonElement item)
    {
        var id = item.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var title = item.TryGetProperty("title", out var tEl) ? tEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        string? body = null;
        if (item.TryGetProperty("body", out var bodyEl) && bodyEl.TryGetProperty("content", out var cEl))
        {
            body = cEl.GetString();
        }

        string? due = null;
        if (item.TryGetProperty("dueDateTime", out var dueEl) && dueEl.TryGetProperty("dateTime", out var dtEl))
        {
            due = dtEl.GetString();
        }

        var status = item.TryGetProperty("status", out var sEl) ? sEl.GetString() : null;
        var web = item.TryGetProperty("webUrl", out var wEl) ? wEl.GetString() : null;
        return new MicrosoftTodoItem(id, title, body, due, status, web);
    }
}