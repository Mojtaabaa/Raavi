using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Built-in page template library categories (P2.02). Extensible identifier stored on <see cref="Template"/>.</summary>
public static class TemplateCategories
{
    public const string General = "General";
    public const string Meeting = "Meeting";
    public const string Decision = "Decision";
    public const string Incident = "Incident";
    public const string System = "System";
    public const string Runbook = "Runbook";
    public const string Policy = "Policy";
    public const int MaxLength = 32;

    public static readonly HashSet<string> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
    {
        General, Meeting, Decision, Incident, System, Runbook, Policy,
    };

    public static string Normalize(string? value)
    {
        var v = (value ?? General).Trim();
        if (v.Length is 0 or > MaxLength)
        {
            throw new DomainException("template.category_invalid", "Template category is not valid.");
        }

        foreach (var known in BuiltIn)
        {
            if (string.Equals(known, v, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        if (!v.All(c => char.IsLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new DomainException("template.category_invalid", "Template category is not valid.");
        }

        return v;
    }

    public static string ForSystemKey(string systemKey) => systemKey switch
    {
        "meeting-minutes" => Meeting,
        "decision-record" => Decision,
        "incident-record" => Incident,
        "system-catalog" => System,
        _ => General,
    };
}