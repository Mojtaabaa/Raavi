using System.Collections.Concurrent;
using System.Text.Json;
using Raavi.Application.Common;
using Raavi.Integrations.Persistence;

namespace Raavi.Integrations.Connectors;

/// <summary>Chooses Jira REST API level 2 (Server/DC) or 3 (Cloud). Result is cached per connector.</summary>
public static class JiraRestApi
{
    public enum Level
    {
        Two = 2,
        Three = 3,
    }

    private static readonly ConcurrentDictionary<(Guid TenantId, Guid ConnectorId), Level> Cache = new();

    public static string Prefix(Level level) => level == Level.Three ? "rest/api/3" : "rest/api/2";

    public static Level GuessFromBaseUrl(string baseUrl)
    {
        var u = (baseUrl ?? string.Empty).Trim().ToLowerInvariant();
        return u.Contains(".atlassian.net", StringComparison.Ordinal) ? Level.Three : Level.Two;
    }

    public static async Task<Level> ResolveAsync(
        IssueConnector connector,
        Guid tenantId,
        Func<string, HttpMethod, string?, CancellationToken, Task<Result<string>>> send,
        CancellationToken ct)
    {
        var key = (tenantId, connector.Id);
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var guess = GuessFromBaseUrl(connector.BaseUrl);
        var other = guess == Level.Two ? Level.Three : Level.Two;
        foreach (var level in new[] { guess, other })
        {
            var path = $"{Prefix(level)}/serverInfo";
            var raw = await send(path, HttpMethod.Get, null, ct).ConfigureAwait(false);
            if (raw.IsSuccess)
            {
                Cache[key] = level;
                return level;
            }
        }

        Cache[key] = guess;
        return guess;
    }

    /// <summary>Jira Cloud v3 expects Atlassian Document Format for the description field on create.</summary>
    public static void WriteDescriptionValue(Utf8JsonWriter writer, string description)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "doc");
        writer.WriteNumber("version", 1);
        writer.WritePropertyName("content");
        writer.WriteStartArray();
        writer.WriteStartObject();
        writer.WriteString("type", "paragraph");
        writer.WritePropertyName("content");
        writer.WriteStartArray();
        writer.WriteStartObject();
        writer.WriteString("type", "text");
        writer.WriteString("text", description);
        writer.WriteEndObject();
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}