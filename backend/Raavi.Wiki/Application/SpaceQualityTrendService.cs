using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record SpaceQualityTrendPointDto(
    string Day,
    int ReviewDue,
    int Stale,
    int NearDuplicate);

/// <summary>Records and reads daily space quality KPI history (P2.07).</summary>
public sealed class SpaceQualityTrendService(WikiDbContext db, SpaceService spaces, IClock clock)
{
    public const int MaxTrendDays = 120;

    public async Task RecordFromSuggestionsAsync(string spaceKey, IReadOnlyList<KnowledgeMaintenanceSuggestion> suggestions, CancellationToken ct)
    {
        var loaded = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (loaded is null || !loaded.CanAdminister)
        {
            return;
        }

        var review = suggestions.Count(s => s.Kind == KnowledgeMaintenanceService.KindReviewDue);
        var stale = suggestions.Count(s => s.Kind == KnowledgeMaintenanceService.KindStaleContent);
        var dup = suggestions.Count(s => s.Kind == KnowledgeMaintenanceService.KindNearDuplicate);
        await UpsertAsync(loaded.Space.Id, review, stale, dup, ct).ConfigureAwait(false);
    }

    /// <summary>Background sweep: one daily row per space (no admin gate).</summary>
    public Task RecordCountsAsync(Guid spaceId, int reviewDue, int stale, int nearDuplicate, CancellationToken ct) =>
        UpsertAsync(spaceId, reviewDue, stale, nearDuplicate, ct);

    public async Task<Result<IReadOnlyList<SpaceQualityTrendPointDto>>> GetTrendAsync(string spaceKey, int days, CancellationToken ct)
    {
        days = Math.Clamp(days, 7, MaxTrendDays);
        var loaded = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<IReadOnlyList<SpaceQualityTrendPointDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var start = today.AddDays(-(days - 1));
        var rows = await db.SpaceQualityDailySnapshots.AsNoTracking()
            .Where(s => s.SpaceId == loaded.Space.Id && s.Day >= start && s.Day <= today)
            .ToListAsync(ct).ConfigureAwait(false);
        var map = rows.ToDictionary(r => r.Day);

        var series = new List<SpaceQualityTrendPointDto>(days);
        for (var d = start; d <= today; d = d.AddDays(1))
        {
            if (map.TryGetValue(d, out var row))
            {
                series.Add(new SpaceQualityTrendPointDto(d.ToString("O", CultureInfo.InvariantCulture), row.ReviewDueCount, row.StaleCount, row.NearDuplicateCount));
            }
            else
            {
                series.Add(new SpaceQualityTrendPointDto(d.ToString("O", CultureInfo.InvariantCulture), 0, 0, 0));
            }
        }

        return Result<IReadOnlyList<SpaceQualityTrendPointDto>>.Success(series);
    }

    private async Task UpsertAsync(Guid spaceId, int review, int stale, int dup, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var now = clock.UtcNow;
        var existing = await db.SpaceQualityDailySnapshots
            .FirstOrDefaultAsync(s => s.SpaceId == spaceId && s.Day == today, ct).ConfigureAwait(false);
        if (existing is null)
        {
            db.SpaceQualityDailySnapshots.Add(SpaceQualityDailySnapshot.Create(spaceId, today, review, stale, dup, now));
        }
        else
        {
            existing.ReplaceCounts(review, stale, dup, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}