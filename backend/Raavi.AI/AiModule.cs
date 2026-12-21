using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Raavi.AI.Handoff;
using Raavi.AI.Persistence;
using Raavi.AI.PromptHub;
using Raavi.Application.Abstractions.Ai;
using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Infrastructure.Http;
using Raavi.Infrastructure.Persistence;

namespace Raavi.AI;

/// <summary>
/// AI module (Phase 11a, ADR-034): an OpenAI-compatible provider per tenant and assistance on single pages. Every AI context is assembled only
/// from content that passed the permission evaluator for the current user (<c>IPageTextReader</c>).
/// </summary>
public sealed record AskRequest(string? Question, string? Space);

public static class AiModule
{
    public const string Name = "ai";

    /// <summary>Requires the Wiki module (<c>IPageTextReader</c>), Identity (<c>IPrincipalDirectory</c>) and ASP.NET Data Protection.</summary>
    public static IServiceCollection AddAiModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddRaaviDbContext<AiDbContext>(configuration, AiDbContext.HistorySchema);
        services.AddOptions<AiOptions>().Bind(configuration.GetSection(AiOptions.Section));
        services.AddOptions<HandoffOptions>().Bind(configuration.GetSection(HandoffOptions.Section));
        services.AddScoped<HandoffProviderCatalog>();
        services.AddScoped<AiHandoffAdminService>();
        services.AddScoped<AiHandoffPreferenceService>();
        services.AddSingleton(sp => new AiHostPolicy(sp.GetRequiredService<IOptions<AiOptions>>().Value.AllowedHosts));
        services.AddHttpClient(AiHttp.ClientName).ConfigurePrimaryHttpMessageHandler(AiHostPolicy.CreateHandler).ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(120));
        services.AddScoped<IAiChat, OpenAiChat>();
        services.AddScoped<IAiEmbedder, OpenAiEmbedder>();
        services.AddScoped<RagIndexer>();
        services.AddScoped<RagService>();
        services.AddScoped<AiIndexJob>();
        services.AddScoped<IContentSearchReindexScheduler, AiContentSearchReindexScheduler>();
        services.AddScoped<AiService>();
        services.AddScoped<IAiTextCompletionService>(sp => sp.GetRequiredService<AiService>());
        services.AddScoped<TaskAiService>();
        services.AddScoped<DailyBriefingService>();
        services.AddScoped<PromptHub.PromptHubService>();
        services.AddScoped<PromptHub.PromptRunService>();
        services.AddScoped<PromptHub.PromptCommunityService>();
        services.AddScoped<PromptHub.PromptContextRegistry>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.PageContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.SelectionContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.SectionContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.PagesContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.SpaceContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.JiraIssueContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.JiraProjectContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.TemplarReportContextProvider>();
        services.AddScoped<PromptHub.IPromptContextProvider, PromptHub.GenericContextProvider>();
        return services;
    }

    public static void MapAiEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPromptHubEndpoints();
        api.MapHandoffEndpoints();
        var g = api.MapGroup("/ai").RequireHostKind(RaaviHostKind.Tenant);
        var members = g.MapGroup(string.Empty).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        var admin = g.MapGroup(string.Empty).RequireAuthorization(RaaviPolicies.TenantAdministrator);

        members.MapGet("/status", async (AiService svc, CancellationToken ct) => Results.Ok(await svc.StatusAsync(ct).ConfigureAwait(false)));
        members.MapPost("/daily-briefing", async (DailyBriefingRequest? body, DailyBriefingService svc, CancellationToken ct) =>
            (await svc.GenerateAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/summary", async (Guid id, AiService svc, CancellationToken ct) => (await svc.SummarizeAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/ask", async (Guid id, AiAskRequest body, AiService svc, CancellationToken ct) => (await svc.AskAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        // EKOS Phase 2: selection from the client only; Edit required (404 if not). Never loads draft body.
        members.MapPost("/pages/{id:guid}/editor/summarize", async (Guid id, AiEditorActionRequest body, AiService svc, CancellationToken ct) =>
            (await svc.EditorSummarizeAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/editor/rewrite", async (Guid id, AiEditorActionRequest body, AiService svc, CancellationToken ct) =>
            (await svc.EditorRewriteAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/editor/expand", async (Guid id, AiEditorActionRequest body, AiService svc, CancellationToken ct) =>
            (await svc.EditorExpandAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/editor/simplify", async (Guid id, AiEditorActionRequest body, AiService svc, CancellationToken ct) =>
            (await svc.EditorSimplifyAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/editor/fix-grammar", async (Guid id, AiEditorActionRequest body, AiService svc, CancellationToken ct) =>
            (await svc.EditorFixGrammarAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/editor/continue", async (Guid id, AiEditorActionRequest body, AiService svc, CancellationToken ct) =>
            (await svc.EditorContinueAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapGet("/pages/{id:guid}/related", async (Guid id, int? take, RagService svc, CancellationToken ct) =>
            (await svc.RelatedAsync(id, take ?? 5, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapGet("/pages/{id:guid}/label-suggestions", async (Guid id, AiService svc, CancellationToken ct) =>
            (await svc.SuggestLabelsAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        members.MapPost("/tasks/draft", async (TaskAiDraftRequest body, TaskAiService svc, CancellationToken ct) =>
            (await svc.DraftAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/tasks/assist", async (TaskAiAssistRequest body, TaskAiService svc, CancellationToken ct) =>
            (await svc.AssistAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapGet("/tasks/risks", async (string? spaceKey, TaskAiService svc, CancellationToken ct) =>
            (await svc.RisksAsync(spaceKey, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapGet("/tasks/{id:guid}/recommend-assignees", async (Guid id, TaskAiService svc, CancellationToken ct) =>
            (await svc.RecommendAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/pages/{id:guid}/tasks/extract", async (Guid id, TaskAiFromPageRequest body, TaskAiService svc, CancellationToken ct) =>
            (await svc.FromPageAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        members.MapPost("/meetings/{id:guid}/tasks/extract", async (Guid id, TaskAiMeetingExtractRequest body, TaskAiService svc, CancellationToken ct) =>
            (await svc.ExtractMeetingAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        // Smart search works with keywords alone (no AI needed); with an embedding model it becomes hybrid. Results are filtered by the caller's own View right.
        members.MapGet("/search", async (
            string? q, string? space, int? take, string? scope, Guid? taskCategory,
            Guid? ownerUserId, Guid? reviewOwnerUserId, string? classification, string? lifecycleStatus, bool? reviewDue,
            string? relationshipType, string? contentType, DateTimeOffset? updatedFrom, DateTimeOffset? updatedTo,
            RagService svc, CancellationToken ct) =>
            (await svc.SearchAsync(q, space, take ?? 10, new DiscoveryContentFilter(
                ownerUserId, reviewOwnerUserId, classification, lifecycleStatus, reviewDue, relationshipType, contentType, updatedFrom, updatedTo), ParseSmartSearchScope(scope), taskCategory, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        static SmartSearchScope ParseSmartSearchScope(string? value) => value?.Trim().ToLowerInvariant() switch
        {
            "pages" or "page" => SmartSearchScope.Pages,
            "tasks" or "task" => SmartSearchScope.Tasks,
            _ => SmartSearchScope.All,
        };
        members.MapPost("/ask", async (AskRequest body, RagService svc, CancellationToken ct) => (await svc.AskAsync(body.Question, body.Space, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        admin.MapGet("/index", async (RagService svc, CancellationToken ct) => Results.Ok(await svc.IndexStatusAsync(ct).ConfigureAwait(false)));
        admin.MapPost("/index/run", async (RagService svc, CancellationToken ct) => Results.Ok(await svc.StartIndexAsync(false, ct).ConfigureAwait(false)));
        admin.MapPost("/index/rebuild", async (RagService svc, CancellationToken ct) => Results.Ok(await svc.StartIndexAsync(true, ct).ConfigureAwait(false)));

        admin.MapGet("/settings", async (AiService svc, HttpContext http, CancellationToken ct) =>
        {
            var dto = await svc.GetSettingsAsync(ct).ConfigureAwait(false);
            return ETags.OkWithETag(http, dto, dto.Revision);
        });
        admin.MapPut("/settings", async (AiSettingsRequest body, AiService svc, HttpContext http, CancellationToken ct) =>
        {
            var current = await svc.GetSettingsAsync(ct).ConfigureAwait(false);
            if (current.Revision == 0)
            {
                // First save: no revision exists yet, so the client sends no precondition.
                return (await svc.PutSettingsAsync(null, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision));
            }

            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.PutSettingsAsync(expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });
        admin.MapGet("/usage", async (AiService svc, CancellationToken ct) => Results.Ok(await svc.UsageAsync(ct).ConfigureAwait(false)));
        admin.MapPost("/test", async (AiService svc, CancellationToken ct) => (await svc.TestConnectionAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }
}
