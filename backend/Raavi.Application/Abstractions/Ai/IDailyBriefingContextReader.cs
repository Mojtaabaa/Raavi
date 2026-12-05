using System.Globalization;
using System.Text;

namespace Raavi.Application.Abstractions.Ai;

public sealed record DailyBriefingTaskLine(string Title, string SpaceKey, string? DueDate, bool IsOverdue, bool DueToday);

public sealed record DailyBriefingMeetingLine(string Title, string WhenLabel, string? SpaceKey);

public sealed record DailyBriefingApprovalLine(string PageTitle, string SpaceKey);

public sealed record DailyBriefingFacts(
    string UserDisplayName,
    DateOnly TodayUtc,
    int UnreadNotifications,
    int PendingCaptures,
    IReadOnlyList<DailyBriefingTaskLine> Tasks,
    IReadOnlyList<DailyBriefingMeetingLine> Meetings,
    IReadOnlyList<DailyBriefingApprovalLine> Approvals)
{
    public string FormatForPrompt()
    {
        var sb = new StringBuilder();
        var ic = CultureInfo.InvariantCulture;
        sb.AppendLine(ic, $"User: {UserDisplayName}");
        sb.AppendLine(ic, $"Date (UTC): {TodayUtc:yyyy-MM-dd}");
        sb.AppendLine(ic, $"Unread notifications: {UnreadNotifications}");
        sb.AppendLine(ic, $"Quick captures saved: {PendingCaptures}");
        sb.AppendLine("Open tasks assigned to the user:");
        if (Tasks.Count == 0)
        {
            sb.AppendLine("(none)");
        }
        else
        {
            foreach (var t in Tasks)
            {
                var flags = t.IsOverdue ? "OVERDUE" : t.DueToday ? "DUE_TODAY" : "open";
                sb.AppendLine(ic, $"- [{flags}] {t.Title} (space {t.SpaceKey}, due {t.DueDate ?? "—"})");
            }
        }

        sb.AppendLine("Meetings in the next 7 days:");
        if (Meetings.Count == 0)
        {
            sb.AppendLine("(none)");
        }
        else
        {
            foreach (var m in Meetings)
            {
                sb.AppendLine(ic, $"- {m.Title} @ {m.WhenLabel}{(m.SpaceKey is { } sk ? $" (space {sk})" : "")}");
            }
        }

        sb.AppendLine("Page publish approvals waiting on the user:");
        if (Approvals.Count == 0)
        {
            sb.AppendLine("(none)");
        }
        else
        {
            foreach (var a in Approvals)
            {
                sb.AppendLine(ic, $"- {a.PageTitle} (space {a.SpaceKey})");
            }
        }

        return sb.ToString();
    }
}

/// <summary>ACL-safe facts for a personal daily briefing (no page bodies).</summary>
public interface IDailyBriefingContextReader
{
    Task<DailyBriefingFacts> GatherAsync(CancellationToken cancellationToken);
}