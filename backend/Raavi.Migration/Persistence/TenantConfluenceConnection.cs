using System.Text.Json;
using Raavi.Domain.Common;

namespace Raavi.Migration.Persistence;

/// <summary>Workspace Confluence source used for single-page import, delta sync, and migration jobs (token protected, tenant-scoped RLS).</summary>
public sealed class TenantConfluenceConnection : Entity, ITenantOwned
{
    public const int MaxUrlLength = 500;
    public const int MaxProtectedTokenLength = 2000;
    public const int MaxSyncJsonLength = 2000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private TenantConfluenceConnection() { }

    public Guid TenantId { get; private set; }

    public string BaseUrl { get; private set; } = string.Empty;

    public string? ProtectedToken { get; private set; }

    public DateTimeOffset? LastDeltaSyncAt { get; private set; }

    public string? SyncSpacesJson { get; private set; }

    public string? SyncKeyMapJson { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public static TenantConfluenceConnection Create(string baseUrl, string protectedToken) => new()
    {
        BaseUrl = baseUrl,
        ProtectedToken = protectedToken,
    };

    public void Update(string baseUrl, string? protectedToken)
    {
        BaseUrl = baseUrl;
        if (!string.IsNullOrWhiteSpace(protectedToken))
        {
            ProtectedToken = protectedToken;
        }
    }

    public void ClearToken() => ProtectedToken = null;

    public void RecordDeltaSync(DateTimeOffset atUtc) => LastDeltaSyncAt = atUtc;

    public void UpdateSyncSettings(IReadOnlyList<string>? spaces, IReadOnlyDictionary<string, string>? keyMap)
    {
        SyncSpacesJson = SerializeSpaces(spaces);
        SyncKeyMapJson = SerializeKeyMap(keyMap);
    }

    public IReadOnlyList<string>? ReadSyncSpaces() => DeserializeSpaces(SyncSpacesJson);

    public IReadOnlyDictionary<string, string>? ReadSyncKeyMap() => DeserializeKeyMap(SyncKeyMapJson);

    public static string? SerializeSpaces(IReadOnlyList<string>? spaces)
    {
        if (spaces is not { Count: > 0 })
        {
            return null;
        }

        var json = JsonSerializer.Serialize(spaces.Where(s => !string.IsNullOrWhiteSpace(s)).Take(200).Select(s => s.Trim()).ToList(), Json);
        return json.Length > MaxSyncJsonLength ? json[..MaxSyncJsonLength] : json;
    }

    public static string? SerializeKeyMap(IReadOnlyDictionary<string, string>? keyMap)
    {
        if (keyMap is not { Count: > 0 })
        {
            return null;
        }

        var trimmed = keyMap
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .Take(200)
            .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim(), StringComparer.OrdinalIgnoreCase);
        if (trimmed.Count == 0)
        {
            return null;
        }

        var json = JsonSerializer.Serialize(trimmed, Json);
        return json.Length > MaxSyncJsonLength ? json[..MaxSyncJsonLength] : json;
    }

    public static IReadOnlyList<string>? DeserializeSpaces(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static IReadOnlyDictionary<string, string>? DeserializeKeyMap(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}