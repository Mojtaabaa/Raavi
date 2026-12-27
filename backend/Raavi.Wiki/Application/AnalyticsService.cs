using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record PageViewSummaryDto(long TotalViews, long Last30DaysViews, IReadOnlyList<DailyViewDto> Daily);

public sealed record DailyViewDto(string Date, int Views);

public sealed record PopularPageDto(Guid ContentId, string? Title, string? SpaceKey, long Views);

public sealed class AnalyticsService(WikiDbContext db, WikiAuthorizer authz, SpaceService spaces, IClock clock, ILogger<AnalyticsService> logger, IErrorSink errorSink)
{
    public const int MaxDailyBars = 30;

    /// <summary>Records one view for the given content. Fire-and-forget from page reads; failures are logged, never thrown.</summary>
    public async Task RecordViewAsync(Guid contentId, Guid tenantId, string? tenantCode, CancellationToken ct)
    {
        try
        {
            var now = clock.UtcNow;
            var bucketHour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, now.Offset);

            // Upsert: increment existing bucket or insert a new one.
            var bucket = await db.PageViewBuckets
                .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.ContentId == contentId && b.BucketHour == bucketHour, ct)
                .ConfigureAwait(false);

            if (bucket is not null)
            {
                bucket.Increment();
            }
            else
            {
                db.PageViewBuckets.Add(PageViewBucket.Create(contentId, tenantId, bucketHour));
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorSinkReporter.ReportBackground(errorSink, logger, ex, $"/internal/analytics/page-view/{contentId:N}", tenantCode, userId: null);
        }
    }

    public async Task<Result<PageViewSummaryDto>> GetPageSummaryAsync(Guid contentId, CancellationToken ct)
    {
        var principal = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        if (!principal.IsActiveMember)
        {
            return Result<PageViewSummaryDto>.Failure(new Error("analytics.forbidden", "Active membership required.", ErrorKind.Forbidden));
        }

        var now = clock.UtcNow;
        var cutoff30 = now.AddDays(-30);
        var cutoff365 = now.AddDays(-365);

        var buckets = await db.PageViewBuckets
            .AsNoTracking()
            .Where(b => b.ContentId == contentId && b.BucketHour >= cutoff365)
            .ToListAsync(ct).ConfigureAwait(false);

        var total = (long)buckets.Sum(b => b.Views);
        var last30 = (long)buckets.Where(b => b.BucketHour >= cutoff30).Sum(b => b.Views);

        // Daily bars for last 30 days
        var daily = buckets
            .Where(b => b.BucketHour >= cutoff30)
            .GroupBy(b => DateOnly.FromDateTime(b.BucketHour.UtcDateTime))
            .Select(g => new DailyViewDto(g.Key.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), g.Sum(b => b.Views)))
            .OrderBy(d => d.Date)
            .ToList();

        return Result<PageViewSummaryDto>.Success(new PageViewSummaryDto(total, last30, daily));
    }

    public async Task<Result<IReadOnlyList<PopularPageDto>>> PopularPagesAsync(string spaceKey, int days, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<IReadOnlyList<PopularPageDto>>.Failure(new Error("space.not_found", "Space not found.", ErrorKind.NotFound));
        }

        var cutoff = clock.UtcNow.AddDays(-Math.Clamp(days, 1, 365));

        // Aggregate in SQL; project to anonymous type (record ctor in GroupBy.Select is not translatable on SQL Server).
        var rows = await db.PageViewBuckets
            .AsNoTracking()
            .Where(b => b.BucketHour >= cutoff)
            .Join(
                db.Nodes.Where(c => c.SpaceId == space.Space.Id && c.DeletedAt == null),
                b => b.ContentId,
                c => c.Id,
                (b, c) => new { b.ContentId, b.Views, c.Title })
            .GroupBy(x => new { x.ContentId, x.Title })
            .Select(g => new { g.Key.ContentId, g.Key.Title, Views = g.Sum(x => x.Views) })
            .OrderByDescending(x => x.Views)
            .Take(20)
            .ToListAsync(ct).ConfigureAwait(false);

        var popular = rows.Select(x => new PopularPageDto(x.ContentId, x.Title, spaceKey, x.Views)).ToList();
        return Result<IReadOnlyList<PopularPageDto>>.Success(popular);
    }
}
