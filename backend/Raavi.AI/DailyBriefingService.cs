using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Common;

namespace Raavi.AI;

public sealed record DailyBriefingRequest(string? Locale);

/// <summary>P1.01 — AI daily briefing from tasks, calendar, approvals, and inbox counts the user may already see on home.</summary>
public sealed class DailyBriefingService(AiService ai, IDailyBriefingContextReader facts)
{
    public async Task<Result<AiAnswerDto>> GenerateAsync(DailyBriefingRequest? request, CancellationToken ct)
    {
        var locale = NormalizeLocale(request?.Locale);
        var gathered = await facts.GatherAsync(ct).ConfigureAwait(false);
        var lang = locale == "fa" ? "Persian (Farsi)" : "English";
        var messages = new List<AiMessage>
        {
            new("system", $"""
You write a short personal daily briefing for one workspace user. Reply in {lang}.
Use 3–6 bullet lines starting with "•". Prioritize overdue tasks, meetings in the next 24 hours, and pending approvals.
Do not invent items that are not in the facts block. Do not mention internal IDs. Plain text only (no markdown headings).
<<<RULES>>>
"""),
            new("user", gathered.FormatForPrompt()),
        };
        var done = await ai.CompleteAsync("daily_briefing", messages, ct).ConfigureAwait(false);
        return done.IsSuccess
            ? Result<AiAnswerDto>.Success(new AiAnswerDto(done.Value.Text, done.Value.Model, done.Value.PromptTokens, done.Value.CompletionTokens, false))
            : Result<AiAnswerDto>.Failure(done.Error!);
    }

    private static string NormalizeLocale(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return "en";
        }

        var t = locale.Trim();
        return t.StartsWith("fa", StringComparison.OrdinalIgnoreCase) ? "fa" : "en";
    }
}