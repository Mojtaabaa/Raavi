using System.Globalization;
using System.Text.Json;

namespace Raavi.Wiki.Domain;

/// <summary>Validation and filter matching for page custom field values (P2.03b).</summary>
public static class PageCustomFieldRules
{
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
}