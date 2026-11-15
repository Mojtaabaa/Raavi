using System.Text.Json;
using System.Text.Json.Serialization;
using Raavi.Application.Common;

namespace Raavi.Wiki.Application;

public sealed record TaskWorkflowDraftStatusWrite(
    string Key,
    string Name,
    string Category,
    string? Color,
    int SortOrder,
    bool IsInitial,
    bool RequiresCompleteGuards);

public sealed record TaskWorkflowDraftTransitionWrite(
    string FromKey,
    string ToKey,
    string? Key,
    string Name,
    string RequiredPermission,
    int SortOrder);

public sealed record TaskWorkflowDraftDocument(
    IReadOnlyList<TaskWorkflowDraftStatusWrite> Statuses,
    IReadOnlyList<TaskWorkflowDraftTransitionWrite> Transitions);

public static class TaskWorkflowDraftJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static TaskWorkflowDraftDocument Parse(string json)
    {
        var doc = JsonSerializer.Deserialize<TaskWorkflowDraftDocument>(json, Options)
            ?? throw new FormatException("empty draft");
        return doc with
        {
            Statuses = doc.Statuses ?? [],
            Transitions = doc.Transitions ?? [],
        };
    }

    public static string Serialize(TaskWorkflowDraftDocument doc) => JsonSerializer.Serialize(doc, Options);
}

public static class TaskWorkflowDraftValidator
{
    public static readonly Error MissingInitial = new("task.workflow.missing_initial", "The workflow needs exactly one initial status.", ErrorKind.Validation);
    public static readonly Error MultipleInitial = new("task.workflow.multiple_initial", "Only one status may be initial.", ErrorKind.Validation);
    public static readonly Error NoTerminal = new("task.workflow.no_terminal", "The workflow needs at least one terminal status.", ErrorKind.Validation);
    public static readonly Error DuplicateKey = new("task.workflow.duplicate_key", "Status keys must be unique.", ErrorKind.Validation);
    public static readonly Error UnknownEndpoint = new("task.workflow.unknown_endpoint", "A transition references an unknown status key.", ErrorKind.Validation);
    public static readonly Error DuplicateEdge = new("task.workflow.duplicate_edge", "Duplicate transition between the same statuses.", ErrorKind.Validation);
    public static readonly Error MissingComplete = new("task.workflow.missing_complete", "Publish a transition with key \"complete\" to a guarded terminal.", ErrorKind.Validation);
    public static readonly Error MissingReopen = new("task.workflow.missing_reopen", "Publish a transition with key \"reopen\" to the initial status.", ErrorKind.Validation);

    public static Error? Validate(TaskWorkflowDraftDocument draft)
    {
        var statuses = draft.Statuses;
        if (statuses.Count == 0)
        {
            return MissingInitial;
        }

        var initial = statuses.Count(s => s.IsInitial);
        if (initial == 0)
        {
            return MissingInitial;
        }

        if (initial > 1)
        {
            return MultipleInitial;
        }

        if (statuses.All(s => s.Category is not ("Terminal" or "Cancelled")))
        {
            return NoTerminal;
        }

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in statuses)
        {
            if (!keys.Add(s.Key.Trim()))
            {
                return DuplicateKey;
            }
        }

        var keySet = keys;
        var edges = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in draft.Transitions)
        {
            if (!keySet.Contains(t.FromKey) || !keySet.Contains(t.ToKey))
            {
                return UnknownEndpoint;
            }

            var edge = $"{t.FromKey}->{t.ToKey}";
            if (!edges.Add(edge))
            {
                return DuplicateEdge;
            }
        }

        var terminalKeys = statuses.Where(s => s.Category is "Terminal" or "Cancelled")
            .Select(s => s.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var hasComplete = draft.Transitions.Any(t =>
            string.Equals(t.Key, "complete", StringComparison.OrdinalIgnoreCase)
            && terminalKeys.Contains(t.ToKey)
            && statuses.First(s => string.Equals(s.Key, t.ToKey, StringComparison.OrdinalIgnoreCase)).RequiresCompleteGuards);
        if (!hasComplete)
        {
            return MissingComplete;
        }

        var initialKey = statuses.First(s => s.IsInitial).Key;
        var hasReopen = draft.Transitions.Any(t =>
            string.Equals(t.Key, "reopen", StringComparison.OrdinalIgnoreCase)
            && string.Equals(t.ToKey, initialKey, StringComparison.OrdinalIgnoreCase));
        if (!hasReopen)
        {
            return MissingReopen;
        }

        return null;
    }
}