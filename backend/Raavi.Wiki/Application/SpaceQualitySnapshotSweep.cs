using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record SpaceQualitySnapshotSweepArgs(int Version = 1);

/// <summary>Tenant job: records daily space quality KPIs for every space (P2.07 nightly).</summary>
public sealed class SpaceQualitySnapshotJob(SpaceQualitySnapshotSweep sweep) : ITenantJob<SpaceQualitySnapshotSweepArgs>
{
    public const string RecurringJobId = "system:space-quality-snapshot";

    public Task ExecuteAsync(SpaceQualitySnapshotSweepArgs args, CancellationToken cancellationToken) =>
        sweep.RunAsync(cancellationToken);
}

/// <summary>Counts maintenance issues per space without per-user view filtering; persists one row per space per day.</summary>
public sealed class SpaceQualitySnapshotSweep(WikiDbContext db, KnowledgeMaintenanceService maintenance, SpaceQualityTrendService trends)
{
    public const int MaxSpacesPerTenant = 500;

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var spaceIds = await db.Spaces.AsNoTracking()
            .OrderBy(s => s.Key)
            .Select(s => s.Id)
            .Take(MaxSpacesPerTenant)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        foreach (var spaceId in spaceIds)
        {
            var (review, stale, dup) = await maintenance.CountQualityMetricsAsync(spaceId, ct).ConfigureAwait(false);
            await trends.RecordCountsAsync(spaceId, review, stale, dup, ct).ConfigureAwait(false);
        }

        return spaceIds.Count;
    }
}