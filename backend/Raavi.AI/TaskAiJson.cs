using System.Globalization;
using System.Text.Json;
using Raavi.Application.Abstractions.Ai;

namespace Raavi.AI;

internal static class TaskAiJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public static bool TryParseDraft(string? text, out TaskAiDraft draft)
    {
        draft = default!;
        var raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return false;
        }

        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return false;
        }

        try
        {
            var doc = JsonSerializer.Deserialize<DraftShape>(raw[start..(end + 1)], Options);
            if (doc is null || string.IsNullOrWhiteSpace(doc.Title))
            {
                return false;
            }

            draft = new TaskAiDraft(
                doc.Title.Trim(),
                string.IsNullOrWhiteSpace(doc.Notes) ? null : doc.Notes.Trim(),
                string.IsNullOrWhiteSpace(doc.Priority) ? "Normal" : doc.Priority.Trim(),
                string.IsNullOrWhiteSpace(doc.DueDate) ? null : doc.DueDate.Trim(),
                string.IsNullOrWhiteSpace(doc.AssigneeName) ? null : doc.AssigneeName.Trim(),
                null,
                string.IsNullOrWhiteSpace(doc.SourceCitation) ? null : doc.SourceCitation.Trim());
            return draft.Title.Length <= 300;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseDraftList(string? text, out List<TaskAiDraft> items)
    {
        items = [];
        var raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return false;
        }

        var start = raw.IndexOf('[');
        var end = raw.LastIndexOf(']');
        if (start >= 0 && end > start)
        {
            try
            {
                var list = JsonSerializer.Deserialize<List<DraftShape>>(raw[start..(end + 1)], Options) ?? [];
                foreach (var doc in list)
                {
                    if (doc.Title is not { Length: > 0 and <= 300 })
                    {
                        continue;
                    }

                    items.Add(new TaskAiDraft(
                        doc.Title.Trim(),
                        string.IsNullOrWhiteSpace(doc.Notes) ? null : doc.Notes.Trim(),
                        string.IsNullOrWhiteSpace(doc.Priority) ? "Normal" : doc.Priority.Trim(),
                        string.IsNullOrWhiteSpace(doc.DueDate) ? null : doc.DueDate.Trim(),
                        string.IsNullOrWhiteSpace(doc.AssigneeName) ? null : doc.AssigneeName.Trim(),
                        null,
                        string.IsNullOrWhiteSpace(doc.SourceCitation) ? null : doc.SourceCitation.Trim()));
                }

                return items.Count > 0;
            }
            catch (JsonException)
            {
                // fall through to single-object parse
            }
        }

        if (TryParseDraft(text, out var one))
        {
            items.Add(one);
            return true;
        }

        return false;
    }

    public static DateOnly? ParseDue(string? due)
    {
        if (string.IsNullOrWhiteSpace(due))
        {
            return null;
        }

        return DateOnly.TryParse(due, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }

    private sealed class DraftShape
    {
        public string? Title { get; set; }

        public string? Notes { get; set; }

        public string? Priority { get; set; }

        public string? DueDate { get; set; }

        public string? AssigneeName { get; set; }

        public string? SourceCitation { get; set; }
    }
}