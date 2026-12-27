using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record TaskWorkloadContributionDto(Guid TaskId, string Title, int AllocatedMinutes);

public sealed record TaskWorkloadBucketDto(
    string PeriodStart,
    string PeriodEnd,
    int CapacityMinutes,
    int AllocatedMinutes,
    int ActualMinutes,
    bool Overloaded,
    IReadOnlyList<TaskWorkloadContributionDto> Contributions);

public sealed record TaskWorkloadUserDto(
    Guid UserId,
    string? UserName,
    IReadOnlyList<TaskWorkloadBucketDto> Buckets,
    int TotalCapacityMinutes,
    int TotalAllocatedMinutes,
    int TotalActualMinutes,
    bool Overloaded);

public sealed record TaskWorkloadDto(string From, string To, string Bucket, IReadOnlyList<TaskWorkloadUserDto> Users);

public sealed class TaskWorkloadService(
    WikiDbContext db,
    SpaceService spaces,
    IPrincipalDirectory directory,
    IOptions<TaskWorkloadOptions> options,
    TaskVisibilityService taskVisibility,
    ICurrentUser current)
{
    public static readonly Error WindowInvalid = new("task.workload_window_invalid", "The workload window is not valid.", ErrorKind.Validation);

    private const int MaxContributionsPerBucket = 25;

    public async Task<Result<TaskWorkloadDto>> GetAsync(
        string spaceKey,
        DateOnly from,
        DateOnly to,
        string bucket,
        CancellationToken ct,
        Guid[]? userIds = null,
        bool includeArchived = false)
    {
        var opt = options.Value;
        if (to < from || to.DayNumber - from.DayNumber > opt.MaxWindowDays)
        {
            return Result<TaskWorkloadDto>.Failure(WindowInvalid);
        }

        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<TaskWorkloadDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var useWeek = string.Equals(bucket, "week", StringComparison.OrdinalIgnoreCase);
        var buckets = BuildBuckets(from, to, useWeek);
        var holidaySet = opt.Holidays.Select(h => DateOnly.Parse(h, CultureInfo.InvariantCulture)).ToHashSet();
        var workingDays = opt.WorkingDays.Length > 0 ? opt.WorkingDays.ToHashSet() : [1, 2, 3, 4, 5];

        var tasks = await taskVisibility.ApplyViewFilter(
                db.WorkTasks.AsNoTracking().Where(t => t.SpaceId == space.Space.Id && (includeArchived || t.ArchivedAt == null)),
                current.UserId)
            .Take(TaskService.MaxListed)
            .ToListAsync(ct).ConfigureAwait(false);
        if (tasks.Count == 0)
        {
            return Result<TaskWorkloadDto>.Success(Empty(from, to, bucket, userIds, buckets, opt));
        }

        var taskIds = tasks.ConvertAll(t => t.Id);
        var allocations = await db.TaskEstimateAllocations.AsNoTracking()
            .Where(a => taskIds.Contains(a.TaskId))
            .ToListAsync(ct).ConfigureAwait(false);
        var timeRows = await db.TaskTimeEntries.AsNoTracking()
            .Where(e => taskIds.Contains(e.TaskId) && e.DeletedAt == null && e.WorkDate >= from && e.WorkDate <= to)
            .Select(e => new { e.TaskId, e.UserId, e.WorkDate, e.DurationMinutes })
            .ToListAsync(ct).ConfigureAwait(false);

        var users = new HashSet<Guid>();
        foreach (var a in allocations)
        {
            users.Add(a.UserId);
        }

        foreach (var e in timeRows)
        {
            users.Add(e.UserId);
        }

        if (userIds is { Length: > 0 })
        {
            users.IntersectWith(userIds);
        }

        var taskById = tasks.ToDictionary(t => t.Id);
        var userList = users.OrderBy(u => u).ToList();
        var names = await directory.GetUserNamesAsync(userList, ct).ConfigureAwait(false);

        var allocByUserBucket = new Dictionary<(Guid User, int Bucket), int>();
        var contribByUserBucket = new Dictionary<(Guid User, int Bucket), List<TaskWorkloadContributionDto>>();
        foreach (var alloc in allocations)
        {
            if (!users.Contains(alloc.UserId))
            {
                continue;
            }

            if (!taskById.TryGetValue(alloc.TaskId, out var task) || !TryTaskSpan(task, out var start, out var end))
            {
                continue;
            }

            var spanStart = start > from ? start : from;
            var spanEnd = end < to ? end : to;
            if (spanEnd < spanStart)
            {
                continue;
            }

            var workDays = CountWorkingDays(spanStart, spanEnd, workingDays, holidaySet);
            if (workDays == 0)
            {
                continue;
            }

            var perDay = alloc.AllocatedMinutes / (double)workDays;
            for (var d = spanStart; d <= spanEnd; d = d.AddDays(1))
            {
                if (!IsWorkingDay(d, workingDays, holidaySet))
                {
                    continue;
                }

                var b = BucketIndex(buckets, d, useWeek);
                if (b < 0)
                {
                    continue;
                }

                var add = (int)Math.Round(perDay);
                var key = (alloc.UserId, b);
                allocByUserBucket[key] = allocByUserBucket.GetValueOrDefault(key) + add;
                if (!contribByUserBucket.TryGetValue(key, out var list))
                {
                    list = [];
                    contribByUserBucket[key] = list;
                }

                if (list.Count < MaxContributionsPerBucket && list.All(c => c.TaskId != task.Id))
                {
                    list.Add(new TaskWorkloadContributionDto(task.Id, task.Title, add));
                }
            }
        }

        var actualByUserBucket = new Dictionary<(Guid User, int Bucket), int>();
        foreach (var e in timeRows)
        {
            if (!users.Contains(e.UserId))
            {
                continue;
            }

            var b = BucketIndex(buckets, e.WorkDate, useWeek);
            if (b < 0)
            {
                continue;
            }

            var key = (e.UserId, b);
            actualByUserBucket[key] = actualByUserBucket.GetValueOrDefault(key) + e.DurationMinutes;
        }

        var dtoUsers = new List<TaskWorkloadUserDto>();
        foreach (var userId in userList)
        {
            var bucketDtos = new List<TaskWorkloadBucketDto>();
            var totalCap = 0;
            var totalAlloc = 0;
            var totalActual = 0;
            var overloaded = false;
            for (var i = 0; i < buckets.Count; i++)
            {
                var (bStart, bEnd) = buckets[i];
                var cap = CapacityInRange(bStart, bEnd, workingDays, holidaySet, opt.DailyCapacityMinutes);
                var alloc = allocByUserBucket.GetValueOrDefault((userId, i));
                var actual = actualByUserBucket.GetValueOrDefault((userId, i));
                var over = alloc > cap;
                overloaded |= over;
                totalCap += cap;
                totalAlloc += alloc;
                totalActual += actual;
                contribByUserBucket.TryGetValue((userId, i), out var contribs);
                bucketDtos.Add(new TaskWorkloadBucketDto(
                    bStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    bEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    cap, alloc, actual, over,
                    contribs ?? []));
            }

            dtoUsers.Add(new TaskWorkloadUserDto(
                userId, names.GetValueOrDefault(userId), bucketDtos, totalCap, totalAlloc, totalActual, overloaded));
        }

        return Result<TaskWorkloadDto>.Success(new TaskWorkloadDto(
            from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            useWeek ? "week" : "day",
            dtoUsers));
    }

    private static TaskWorkloadDto Empty(
        DateOnly from,
        DateOnly to,
        string bucket,
        Guid[]? userIds,
        List<(DateOnly Start, DateOnly End)> buckets,
        TaskWorkloadOptions opt) =>
        new(
            from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.Equals(bucket, "week", StringComparison.OrdinalIgnoreCase) ? "week" : "day",
            userIds is { Length: > 0 }
                ? userIds.Select(id => new TaskWorkloadUserDto(id, null, [], 0, 0, 0, false)).ToList()
                : []);

    private static bool TryTaskSpan(WorkTask task, out DateOnly start, out DateOnly end)
    {
        var s = task.StartDate ?? task.DueDate;
        var e = task.DueDate ?? task.StartDate;
        if (s is null || e is null)
        {
            start = default;
            end = default;
            return false;
        }

        start = s.Value;
        end = e.Value;
        if (end < start)
        {
            (start, end) = (end, start);
        }

        return true;
    }

    private static List<(DateOnly Start, DateOnly End)> BuildBuckets(DateOnly from, DateOnly to, bool week)
    {
        var list = new List<(DateOnly, DateOnly)>();
        if (week)
        {
            var d = StartOfWeek(from);
            while (d <= to)
            {
                var end = d.AddDays(6);
                var bStart = d < from ? from : d;
                var bEnd = end > to ? to : end;
                list.Add((bStart, bEnd));
                d = d.AddDays(7);
            }

            return list;
        }

        for (var d = from; d <= to; d = d.AddDays(1))
        {
            list.Add((d, d));
        }

        return list;
    }

    private static int BucketIndex(List<(DateOnly Start, DateOnly End)> buckets, DateOnly day, bool week)
    {
        for (var i = 0; i < buckets.Count; i++)
        {
            var (s, e) = buckets[i];
            if (day >= s && day <= e)
            {
                return i;
            }

            if (!week && s > day)
            {
                break;
            }
        }

        return -1;
    }

    private static DateOnly StartOfWeek(DateOnly day)
    {
        var iso = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
        return day.AddDays(1 - iso);
    }

    private static int IsoWeekday(DateOnly day) => day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;

    private static bool IsWorkingDay(DateOnly day, HashSet<int> workingDays, HashSet<DateOnly> holidays) =>
        workingDays.Contains(IsoWeekday(day)) && !holidays.Contains(day);

    private static int CountWorkingDays(DateOnly from, DateOnly to, HashSet<int> workingDays, HashSet<DateOnly> holidays)
    {
        var n = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (IsWorkingDay(d, workingDays, holidays))
            {
                n++;
            }
        }

        return n;
    }

    private static int CapacityInRange(DateOnly from, DateOnly to, HashSet<int> workingDays, HashSet<DateOnly> holidays, int dailyMinutes) =>
        CountWorkingDays(from, to, workingDays, holidays) * dailyMinutes;
}