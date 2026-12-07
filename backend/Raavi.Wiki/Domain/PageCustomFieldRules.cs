using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Raavi.Wiki.Domain;

/// <summary>Validation and filter matching for page custom field values (P2.03b).</summary>
public static class PageCustomFieldRules
{
    public const char WorkflowConditionSeparator = '|';
    public static bool HasValue(DbColumn col, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (!values.TryGetValue(col.Id, out var v))
        {
            return false;
        }

        if (v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return false;
        }

        return col.Type switch
        {
            DbColumnType.Checkbox => v.ValueKind is JsonValueKind.True or JsonValueKind.False,
            DbColumnType.Text or DbColumnType.Url => v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()),
            DbColumnType.Select => v.ValueKind == JsonValueKind.String && col.Options.Any(o => o.Id == v.GetString()),
            DbColumnType.Date => v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()),
            DbColumnType.Number => v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d),
            _ => false,
        };
    }

    public static IReadOnlyList<string> MissingRequiredNames(IReadOnlyList<DbColumn> fields, IReadOnlyDictionary<string, JsonElement>? values) =>
        fields.Where(f => f.Required && !HasValue(f, values ?? new Dictionary<string, JsonElement>())).Select(f => f.Name).ToList();

    public static IReadOnlyList<DbColumn> RequestFormFields(IReadOnlyList<DbColumn> fields) =>
        fields.Where(f => f.OnRequestForm).ToList();

    public static IReadOnlyList<string> MissingRequestFormNames(IReadOnlyList<DbColumn> fields, IReadOnlyDictionary<string, JsonElement>? values)
    {
        var map = values ?? new Dictionary<string, JsonElement>();
        return RequestFormFields(fields).Where(f => f.Required && !HasValue(f, map)).Select(f => f.Name).ToList();
    }

    /// <summary>Plain text appended to smart-search index chunks (P2.03b).</summary>
    public static string FormatSearchText(IReadOnlyList<DbColumn> fields, IReadOnlyDictionary<string, JsonElement>? values)
    {
        if (fields.Count == 0)
        {
            return string.Empty;
        }

        var map = values ?? new Dictionary<string, JsonElement>();
        var sb = new StringBuilder();
        foreach (var col in fields)
        {
            if (!HasValue(col, map))
            {
                continue;
            }

            sb.Append(col.Name).Append(": ");
            sb.Append(DisplaySearchValue(col, map)).Append('\n');
        }

        return sb.ToString().TrimEnd();
    }

    private static string DisplaySearchValue(DbColumn col, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (!values.TryGetValue(col.Id, out var v))
        {
            return string.Empty;
        }

        return col.Type switch
        {
            DbColumnType.Select => col.Options.FirstOrDefault(o => o.Id == v.GetString())?.Label ?? v.GetString() ?? string.Empty,
            DbColumnType.Checkbox => v.ValueKind == JsonValueKind.True ? "true" : "false",
            DbColumnType.Number => v.ValueKind == JsonValueKind.Number ? v.GetRawText() : string.Empty,
            _ => v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : v.GetRawText(),
        };
    }

    /// <summary>Exact filter match (Select: option id; Checkbox: true/false; others: string form).</summary>
    public static bool MatchesFilter(DbColumn col, IReadOnlyDictionary<string, JsonElement> values, string wanted)
    {
        wanted = (wanted ?? string.Empty).Trim();
        var has = values.TryGetValue(col.Id, out var v);
        switch (col.Type)
        {
            case DbColumnType.Select:
                return wanted.Length == 0 ? !has : has && v.ValueKind == JsonValueKind.String && v.GetString() == wanted;
            case DbColumnType.Checkbox:
                var on = has && v.ValueKind == JsonValueKind.True;
                return string.Equals(wanted, on ? "true" : "false", StringComparison.OrdinalIgnoreCase);
            case DbColumnType.Number:
                return wanted.Length == 0
                    ? !has
                    : has && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d)
                        && double.TryParse(wanted, NumberStyles.Float, CultureInfo.InvariantCulture, out var w)
                        && Math.Abs(d - w) < 1e-9;
            default:
                return wanted.Length == 0
                    ? !has
                    : has && v.ValueKind == JsonValueKind.String && string.Equals(v.GetString()?.Trim(), wanted, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool TryParseWorkflowCondition(string value, out string fieldId, out string compareText)
    {
        fieldId = string.Empty;
        compareText = string.Empty;
        var idx = value.IndexOf(WorkflowConditionSeparator);
        if (idx < 0)
        {
            return false;
        }

        fieldId = value[..idx].Trim();
        if (fieldId.Length is 0 or > 40 || fieldId.Contains(WorkflowConditionSeparator))
        {
            return false;
        }

        compareText = value[(idx + 1)..].Trim();
        return true;
    }

    public static string FormatWorkflowCondition(string fieldId, string compareText) =>
        $"{fieldId}{WorkflowConditionSeparator}{compareText}";

    public static bool MatchesWorkflowCondition(DbColumn col, IReadOnlyDictionary<string, JsonElement> values, WfOperator op, string compareText)
    {
        switch (op)
        {
            case WfOperator.Has:
                return HasValue(col, values);
            case WfOperator.Equals:
                return MatchesFilter(col, values, compareText);
            case WfOperator.Contains:
                if (!values.TryGetValue(col.Id, out var v) || v.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                return (v.GetString() ?? string.Empty).Contains(compareText, StringComparison.OrdinalIgnoreCase);
            case WfOperator.StartsWith:
                if (!values.TryGetValue(col.Id, out v) || v.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                return (v.GetString() ?? string.Empty).StartsWith(compareText, StringComparison.OrdinalIgnoreCase);
            default:
                return false;
        }
    }
}