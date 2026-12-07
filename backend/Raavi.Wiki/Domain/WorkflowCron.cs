using System.Globalization;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>UTC cron (5 fields: minute hour day month day-of-week). Supports * and integers; used by <see cref="WorkflowTriggers.ScheduleCron"/>.</summary>
internal static class WorkflowCron
{
    public const int MaxLength = 100;

    public static void Validate(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            throw new DomainException("workflow.cron_invalid", "A schedule trigger needs a cron expression.");
        }

        if (expression.Length > MaxLength)
        {
            throw new DomainException("workflow.cron_invalid", $"Cron expressions are limited to {MaxLength} characters.");
        }

        var parts = expression.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5)
        {
            throw new DomainException("workflow.cron_invalid", "Use five fields: minute hour day month day-of-week (UTC).");
        }

        _ = ParseField(parts[0], 0, 59);
        _ = ParseField(parts[1], 0, 23);
        _ = ParseField(parts[2], 1, 31);
        _ = ParseField(parts[3], 1, 12);
        _ = ParseField(parts[4], 0, 7);
    }

    public static bool IsDue(string expression, DateTimeOffset utcNow)
    {
        var parts = expression.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5)
        {
            return false;
        }

        var t = utcNow.UtcDateTime;
        return Matches(parts[0], t.Minute, 0, 59)
            && Matches(parts[1], t.Hour, 0, 23)
            && Matches(parts[2], t.Day, 1, 31)
            && Matches(parts[3], t.Month, 1, 12)
            && MatchesDow(parts[4], t);
    }

    private static HashSet<int> ParseField(string field, int min, int max)
    {
        if (field == "*")
        {
            return [];
        }

        var set = new HashSet<int>();
        foreach (var part in field.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n < min || n > max)
            {
                throw new DomainException("workflow.cron_invalid", "Cron fields must be * or integers in range.");
            }

            set.Add(n);
        }

        if (set.Count == 0)
        {
            throw new DomainException("workflow.cron_invalid", "Cron fields must be * or integers in range.");
        }

        return set;
    }

    private static bool Matches(string field, int value, int min, int max)
    {
        if (field == "*")
        {
            return true;
        }

        var set = ParseField(field, min, max);
        return set.Contains(value);
    }

    private static bool MatchesDow(string field, DateTime utc)
    {
        if (field == "*")
        {
            return true;
        }

        var dow = (int)utc.DayOfWeek;
        var set = ParseField(field, 0, 7);
        return set.Contains(dow) || (set.Contains(7) && dow == 0);
    }
}