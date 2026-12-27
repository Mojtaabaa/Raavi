using System.Globalization;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Identity;

namespace Raavi.Wiki.Application;

public sealed class DailyBriefingContextReader(
    TaskService tasks,
    CalendarService calendar,
    ApprovalService approvals,
    NotificationService notifications,
    QuickCaptureService captures,
    ICurrentUser current,
    IPrincipalDirectory directory)
    : IDailyBriefingContextReader
{
    private const int MaxLines = 10;

    public async Task<DailyBriefingFacts> GatherAsync(CancellationToken cancellationToken)
    {
        var me = current.UserId;
        var names = await directory.GetUserNamesAsync([me], cancellationToken).ConfigureAwait(false);
        var displayName = names.GetValueOrDefault(me) ?? "";

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var todayYmd = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var openTasks = await tasks.MineAsync("Open", cancellationToken).ConfigureAwait(false);
        var taskLines = openTasks
            .OrderByDescending(t => t.IsOverdue)
            .ThenBy(t => t.DueDate ?? "9999")
            .Take(MaxLines)
            .Select(t => new DailyBriefingTaskLine(
                t.Title,
                t.SpaceKey,
                t.DueDate,
                t.IsOverdue,
                !t.IsOverdue && string.Equals(t.DueDate, todayYmd, StringComparison.Ordinal)))
            .ToList();

        var meetingLines = new List<DailyBriefingMeetingLine>();
        var occ = await calendar.OccurrencesAsync(null, today, today.AddDays(7), cancellationToken).ConfigureAwait(false);
        if (occ.IsSuccess)
        {
            meetingLines = occ.Value
                .OrderBy(o => o.StartUtc ?? DateTimeOffset.MinValue)
                .Take(MaxLines)
                .Select(o => new DailyBriefingMeetingLine(
                    o.Title,
                    o.AllDay ? o.StartDate : $"{o.StartDate} {o.StartTime ?? ""}".Trim(),
                    o.SpaceKey))
                .ToList();
        }

        var approvalLines = new List<DailyBriefingApprovalLine>();
        var inbox = await approvals.ListAsync("inbox", cancellationToken).ConfigureAwait(false);
        if (inbox.IsSuccess)
        {
            approvalLines = inbox.Value
                .Take(MaxLines)
                .Select(a => new DailyBriefingApprovalLine(a.ContentTitle, a.SpaceKey))
                .ToList();
        }

        var unread = await notifications.UnreadCountAsync(cancellationToken).ConfigureAwait(false);
        var captureCount = (await captures.ListMineAsync(cancellationToken).ConfigureAwait(false)).Count;

        return new DailyBriefingFacts(displayName, today, unread, captureCount, taskLines, meetingLines, approvalLines);
    }
}