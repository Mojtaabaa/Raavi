using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user push of a Raavi task to an external todo provider (Microsoft To Do / Google Tasks).</summary>
public sealed class TaskExternalTodoLink : Entity, ITenantOwned
{
    public const int MaxProviderLength = 16;
    public const int MaxExternalIdLength = 256;
    public const int MaxUrlLength = 2000;

    private TaskExternalTodoLink() { }

    public Guid TenantId { get; private set; }

    public Guid TaskId { get; private set; }

    public Guid UserId { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string ExternalListId { get; private set; } = string.Empty;

    public string ExternalTaskId { get; private set; } = string.Empty;

    public string? WebUrl { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastSyncedAt { get; private set; }

    public static TaskExternalTodoLink Create(
        Guid taskId,
        Guid userId,
        string provider,
        string listId,
        string externalTaskId,
        string? webUrl,
        DateTimeOffset now)
    {
        provider = NormalizeProvider(provider);
        listId = NormalizeExternalId(listId);
        externalTaskId = NormalizeExternalId(externalTaskId);
        return new TaskExternalTodoLink
        {
            TaskId = taskId,
            UserId = userId,
            Provider = provider,
            ExternalListId = listId,
            ExternalTaskId = externalTaskId,
            WebUrl = NormalizeUrl(webUrl),
            CreatedAt = now,
            LastSyncedAt = now,
        };
    }

    public void TouchSync(DateTimeOffset now) => LastSyncedAt = now;

    public void ReplaceExternal(string listId, string externalTaskId, string? webUrl, DateTimeOffset now)
    {
        ExternalListId = NormalizeExternalId(listId);
        ExternalTaskId = NormalizeExternalId(externalTaskId);
        WebUrl = NormalizeUrl(webUrl);
        TouchSync(now);
    }

    public static string NormalizeProvider(string provider)
    {
        var p = (provider ?? string.Empty).Trim().ToLowerInvariant();
        if (p is not "microsoft" and not "google")
        {
            throw new DomainException("task.external_provider_invalid", "External todo provider is not valid.");
        }

        return p;
    }

    private static string NormalizeExternalId(string id)
    {
        var t = (id ?? string.Empty).Trim();
        if (t.Length is 0 or > MaxExternalIdLength)
        {
            throw new DomainException("task.external_id_invalid", "External task id is not valid.");
        }

        return t;
    }

    private static string? NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var t = url.Trim();
        return t.Length > MaxUrlLength ? t[..MaxUrlLength] : t;
    }
}