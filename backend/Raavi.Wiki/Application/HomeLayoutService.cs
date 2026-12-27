using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record HomeLayoutDto(IReadOnlyDictionary<string, bool> Widgets);

public sealed record PutHomeLayoutRequest(IReadOnlyDictionary<string, bool>? Widgets);

public sealed record MergeHomeLayoutRequest(IReadOnlyDictionary<string, bool>? Widgets);

/// <summary>Server-backed home widget toggles (P1.01).</summary>
public sealed class HomeLayoutService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public static readonly string[] KnownWidgetIds =
    [
        "activityChart",
        "myDay",
        "spaces",
        "favorites",
        "recent",
        "drafts",
        "reviewDue",
        "recentActivity",
        "captures",
        "aiBriefing",
    ];

    private static readonly Dictionary<string, bool> Defaults =
        KnownWidgetIds.ToDictionary(id => id, _ => true, StringComparer.Ordinal);

    public async Task<HomeLayoutDto> GetMineAsync(CancellationToken ct)
    {
        var row = await db.HomeUserPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == current.UserId, ct).ConfigureAwait(false);
        if (row is null)
        {
            return new HomeLayoutDto(Defaults);
        }

        return new HomeLayoutDto(MergeWithDefaults(ParseWidgets(row.WidgetsJson)));
    }

    public async Task<Result<HomeLayoutDto>> PutAsync(PutHomeLayoutRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var normalized = Normalize(request.Widgets);
        return await SaveAsync(normalized, ct).ConfigureAwait(false);
    }

    public async Task<Result<HomeLayoutDto>> MergeFromClientAsync(MergeHomeLayoutRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var currentLayout = (await GetMineAsync(ct).ConfigureAwait(false)).Widgets.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        if (request.Widgets is not null)
        {
            foreach (var (key, value) in request.Widgets)
            {
                if (IsKnown(key))
                {
                    currentLayout[key] = value;
                }
            }
        }

        return await SaveAsync(currentLayout, ct).ConfigureAwait(false);
    }

    private async Task<Result<HomeLayoutDto>> SaveAsync(Dictionary<string, bool> normalized, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(normalized);
        var me = current.UserId;
        var now = clock.UtcNow;
        var row = await db.HomeUserPreferences.FirstOrDefaultAsync(p => p.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            row = HomeUserPreference.Create(me, now);
            row.SetWidgetsJson(json, now);
            db.HomeUserPreferences.Add(row);
        }
        else
        {
            row.SetWidgetsJson(json, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<HomeLayoutDto>.Success(new HomeLayoutDto(normalized));
    }

    private static bool IsKnown(string key) => Defaults.ContainsKey(key);

    private static Dictionary<string, bool> Normalize(IReadOnlyDictionary<string, bool>? widgets)
    {
        var dict = new Dictionary<string, bool>(Defaults, StringComparer.Ordinal);
        if (widgets is null)
        {
            return dict;
        }

        foreach (var (key, value) in widgets)
        {
            if (IsKnown(key))
            {
                dict[key] = value;
            }
        }

        return dict;
    }

    private static Dictionary<string, bool> MergeWithDefaults(IReadOnlyDictionary<string, bool> stored) =>
        Normalize(stored);

    private static Dictionary<string, bool> ParseWidgets(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Defaults;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
            return parsed is null ? Defaults : Normalize(parsed);
        }
        catch (JsonException)
        {
            return Defaults;
        }
    }
}