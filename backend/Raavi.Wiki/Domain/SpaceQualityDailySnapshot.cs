using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Daily knowledge-quality KPI counts for a space (P2.07 trends).</summary>
public sealed class SpaceQualityDailySnapshot : Entity, ITenantOwned
{
    private SpaceQualityDailySnapshot() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public DateOnly Day { get; private set; }

    public int ReviewDueCount { get; private set; }

    public int StaleCount { get; private set; }

    public int NearDuplicateCount { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public void ReplaceCounts(int reviewDue, int stale, int nearDuplicate, DateTimeOffset recordedAt)
    {
        ReviewDueCount = Math.Max(0, reviewDue);
        StaleCount = Math.Max(0, stale);
        NearDuplicateCount = Math.Max(0, nearDuplicate);
        RecordedAt = recordedAt;
    }

    public static SpaceQualityDailySnapshot Create(Guid spaceId, DateOnly day, int reviewDue, int stale, int nearDuplicate, DateTimeOffset recordedAt) =>
        new()
        {
            SpaceId = spaceId,
            Day = day,
            ReviewDueCount = Math.Max(0, reviewDue),
            StaleCount = Math.Max(0, stale),
            NearDuplicateCount = Math.Max(0, nearDuplicate),
            RecordedAt = recordedAt,
        };
}