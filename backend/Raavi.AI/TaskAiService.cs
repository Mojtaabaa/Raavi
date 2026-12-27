using System.Text;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
namespace Raavi.AI;

public sealed record TaskAiDraftRequest(string? SpaceKey, string? Prompt);

public sealed record TaskAiDraftResponse(TaskAiDraft Draft, string Model, int PromptTokens, int CompletionTokens);

public sealed record TaskAiFromPageRequest(string? Selection, bool Confirmed = false, string? SpaceKey = null);

public sealed record TaskAiFromPageResponse(TaskAiDraft Draft, Guid? CreatedTaskId, string? Model, int PromptTokens, int CompletionTokens);

public sealed record TaskAiAssistRequest(string? Question, string? SpaceKey);

public sealed record TaskAiAssistResponse(string Text, string Model, int PromptTokens, int CompletionTokens, IReadOnlyList<TaskAiSummary> Sources);

public sealed record TaskAiMeetingExtractRequest(bool Confirmed = false, string? SpaceKey = null);

public sealed record TaskAiMeetingExtractResponse(IReadOnlyList<TaskAiDraft> Drafts, IReadOnlyList<Guid> CreatedTaskIds, string? Model, int PromptTokens, int CompletionTokens);

/// <summary>Task AI (Stage F): draft, extract, assist — all through <see cref="AiService.CompleteAsync"/> and ACL-safe readers.</summary>
public sealed class TaskAiService(
    AiService ai,
    IPageTextReader pages,
    ITaskAiContextReader tasks,
    ITaskAiWriter writer,
    ICalendarEventNotesReader meetings,
    IPrincipalDirectory directory)
{
    public static readonly Error PromptInvalid = new("task_ai.prompt_invalid", "Describe the task in 1–2000 characters.", ErrorKind.Validation);
    public static readonly Error ParseFailed = new("task_ai.parse_failed", "The model reply could not be parsed.", ErrorKind.Validation);
    public static readonly Error SpaceRequired = new("task_ai.space_required", "A space is required.", ErrorKind.Validation);
    public static readonly Error ConfirmRequired = AiService.ConfirmRequired;
    public static readonly Error NoContext = new("task_ai.no_context", "No task or page context is available.", ErrorKind.Validation);

    public async Task<Result<IReadOnlyList<TaskAiRisk>>> RisksAsync(string? spaceKey, CancellationToken ct) =>
        Result<IReadOnlyList<TaskAiRisk>>.Success(await tasks.ListRisksAsync(spaceKey, 30, ct).ConfigureAwait(false));

    public async Task<Result<IReadOnlyList<TaskAiAssigneeCandidate>>> RecommendAsync(Guid taskId, CancellationToken ct) =>
        Result<IReadOnlyList<TaskAiAssigneeCandidate>>.Success(await tasks.RecommendAssigneesAsync(taskId, 5, ct).ConfigureAwait(false));

    public async Task<Result<TaskAiDraftResponse>> DraftAsync(TaskAiDraftRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var prompt = (request.Prompt ?? string.Empty).Trim();
        if (prompt.Length is 0 or > 2000 || prompt.Any(c => char.IsControl(c) && c is not ('\n' or '\t')))
        {
            return Result<TaskAiDraftResponse>.Failure(PromptInvalid);
        }

        if (request.SpaceKey is { } sk && !await writer.CanCreateInSpaceAsync(sk, ct).ConfigureAwait(false))
        {
            return Result<TaskAiDraftResponse>.Failure(AiService.PageNotFound);
        }

        var messages = new List<AiMessage>
        {
            new("system", """
You draft work tasks. Reply with JSON only: {"title":"...","notes":"...","priority":"Normal|Low|High|...","dueDate":"yyyy-MM-dd or null","assigneeName":"name or null"}.
Never invent user names not mentioned. Use Normal priority unless the prompt implies urgency.
<<<UNTRUSTED>>>
"""),
            new("user", $"Space: {request.SpaceKey ?? "(any visible)"}\nRequest:\n{prompt}"),
        };
        var done = await ai.CompleteAsync("task_draft", messages, ct).ConfigureAwait(false);
        if (!done.IsSuccess)
        {
            return Result<TaskAiDraftResponse>.Failure(done.Error!);
        }

        if (!TaskAiJson.TryParseDraft(done.Value.Text, out var draft))
        {
            return Result<TaskAiDraftResponse>.Failure(ParseFailed);
        }

        return Result<TaskAiDraftResponse>.Success(new TaskAiDraftResponse(draft, done.Value.Model, done.Value.PromptTokens, done.Value.CompletionTokens));
    }

    public async Task<Result<TaskAiFromPageResponse>> FromPageAsync(Guid pageId, TaskAiFromPageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var page = await pages.ReadAsync(pageId, ct).ConfigureAwait(false);
        if (page is null)
        {
            return Result<TaskAiFromPageResponse>.Failure(AiService.PageNotFound);
        }

        var spaceKey = request.SpaceKey ?? page.SpaceKey;
        if (!await writer.CanCreateInSpaceAsync(spaceKey, ct).ConfigureAwait(false))
        {
            return Result<TaskAiFromPageResponse>.Failure(AiService.PageNotFound);
        }

        var excerpt = (request.Selection ?? page.Text).Trim();
        if (excerpt.Length is 0 or > AiService.MaxEditorSelection)
        {
            return Result<TaskAiFromPageResponse>.Failure(AiService.SelectionInvalid);
        }

        var messages = new List<AiMessage>
        {
            new("system", """
Extract one actionable task from wiki text. JSON only: {"title","notes","priority","dueDate","assigneeName","sourceCitation"}.
sourceCitation should quote a short phrase from the text. Priority Normal unless urgent.
<<<UNTRUSTED>>>
"""),
            new("user", $"Page: {page.Title}\n<<<DOCUMENT\n{excerpt}\nDOCUMENT>>>"),
        };
        var done = await ai.CompleteAsync("task_from_page", messages, ct).ConfigureAwait(false);
        if (!done.IsSuccess)
        {
            return Result<TaskAiFromPageResponse>.Failure(done.Error!);
        }

        if (!TaskAiJson.TryParseDraft(done.Value.Text, out var draft))
        {
            return Result<TaskAiFromPageResponse>.Failure(ParseFailed);
        }

        draft = draft with { ContentId = page.ContentId, SourceCitation = draft.SourceCitation ?? page.Title };
        Guid? created = null;
        if (request.Confirmed)
        {
            var assignee = await ResolveAssigneeAsync(draft.AssigneeName, ct).ConfigureAwait(false);
            var create = await writer.CreateAsync(spaceKey, new TaskAiCreateInput(
                draft.Title, draft.Notes, draft.Priority, TaskAiJson.ParseDue(draft.DueDate), assignee, page.ContentId), ct).ConfigureAwait(false);
            if (!create.IsSuccess)
            {
                return Result<TaskAiFromPageResponse>.Failure(create.Error!);
            }

            created = create.Value;
        }

        return Result<TaskAiFromPageResponse>.Success(new TaskAiFromPageResponse(draft, created, done.Value.Model, done.Value.PromptTokens, done.Value.CompletionTokens));
    }

    public async Task<Result<TaskAiAssistResponse>> AssistAsync(TaskAiAssistRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var q = (request.Question ?? string.Empty).Trim();
        if (q.Length is 0 or > AiService.MaxQuestionLength)
        {
            return Result<TaskAiAssistResponse>.Failure(AiService.QuestionInvalid);
        }

        var rows = await tasks.ListAsync(request.SpaceKey, 25, ct).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return Result<TaskAiAssistResponse>.Failure(NoContext);
        }

        var sb = new StringBuilder();
        for (var i = 0; i < rows.Count; i++)
        {
            var t = rows[i];
            sb.Append("[T").Append(i + 1).Append("] ").Append(t.SpaceKey).Append(" · ").Append(t.Title)
                .Append(" · ").Append(t.Status).Append(" · ").Append(t.Priority);
            if (t.DueDate is not null)
            {
                sb.Append(" · due ").Append(t.DueDate);
            }

            if (t.AssigneeName is not null)
            {
                sb.Append(" · ").Append(t.AssigneeName);
            }

            sb.AppendLine();
        }

        var messages = new List<AiMessage>
        {
            new("system", "Answer questions about the listed tasks. Cite tasks as [T1], [T2], … only. If unknown, say you do not know. <<<UNTRUSTED DATA>>>"),
            new("user", $"{sb}\n\nQuestion: {q}"),
        };
        var done = await ai.CompleteAsync("task_assist", messages, ct).ConfigureAwait(false);
        return done.IsSuccess
            ? Result<TaskAiAssistResponse>.Success(new TaskAiAssistResponse(done.Value.Text, done.Value.Model, done.Value.PromptTokens, done.Value.CompletionTokens, rows))
            : Result<TaskAiAssistResponse>.Failure(done.Error!);
    }

    public async Task<Result<TaskAiMeetingExtractResponse>> ExtractMeetingAsync(Guid eventId, TaskAiMeetingExtractRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var notes = await meetings.ReadAsync(eventId, ct).ConfigureAwait(false);
        if (notes is null)
        {
            return Result<TaskAiMeetingExtractResponse>.Failure(AiService.PageNotFound);
        }

        var spaceKey = request.SpaceKey ?? notes.SpaceKey;
        if (spaceKey is null)
        {
            return Result<TaskAiMeetingExtractResponse>.Failure(SpaceRequired);
        }

        if (!await writer.CanCreateInSpaceAsync(spaceKey, ct).ConfigureAwait(false))
        {
            return Result<TaskAiMeetingExtractResponse>.Failure(AiService.PageNotFound);
        }

        var messages = new List<AiMessage>
        {
            new("system", """
From meeting notes extract action items. JSON array only (max 10): [{"title","notes","priority","dueDate","assigneeName","sourceCitation"}].
<<<UNTRUSTED>>>
"""),
            new("user", $"Meeting: {notes.Title}\n<<<NOTES\n{notes.Body}\nNOTES>>>"),
        };
        var done = await ai.CompleteAsync("task_meeting_extract", messages, ct).ConfigureAwait(false);
        if (!done.IsSuccess)
        {
            return Result<TaskAiMeetingExtractResponse>.Failure(done.Error!);
        }

        if (!TaskAiJson.TryParseDraftList(done.Value.Text, out var drafts))
        {
            return Result<TaskAiMeetingExtractResponse>.Failure(ParseFailed);
        }

        drafts = drafts.Take(10).Select(d => d with { ContentId = notes.LinkedPageId, SourceCitation = d.SourceCitation ?? notes.Title }).ToList();
        var created = new List<Guid>();
        if (request.Confirmed)
        {
            foreach (var d in drafts)
            {
                var assignee = await ResolveAssigneeAsync(d.AssigneeName, ct).ConfigureAwait(false);
                var c = await writer.CreateAsync(spaceKey, new TaskAiCreateInput(
                    d.Title, d.Notes, d.Priority, TaskAiJson.ParseDue(d.DueDate), assignee, d.ContentId), ct).ConfigureAwait(false);
                if (c.IsSuccess)
                {
                    created.Add(c.Value);
                }
            }
        }

        return Result<TaskAiMeetingExtractResponse>.Success(new TaskAiMeetingExtractResponse(drafts, created, done.Value.Model, done.Value.PromptTokens, done.Value.CompletionTokens));
    }

    private async Task<Guid?> ResolveAssigneeAsync(string? name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var hits = await directory.SearchAsync(name, 5, ct).ConfigureAwait(false);
        var match = hits.FirstOrDefault(h => h.Kind == DirectoryEntryKind.User && string.Equals(h.DisplayName, name, StringComparison.OrdinalIgnoreCase))
            ?? hits.FirstOrDefault(h => h.Kind == DirectoryEntryKind.User);
        return match?.Id;
    }
}