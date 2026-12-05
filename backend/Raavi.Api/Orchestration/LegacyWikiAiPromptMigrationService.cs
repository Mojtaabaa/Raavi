using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.AI.Persistence;
using Raavi.AI.PromptHub;
using Raavi.Application.Abstractions.Wiki;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Api.Orchestration;

/// <summary>One-time migration from <c>content.AiPrompts</c> (legacy wiki AI prompts) into Prompt Hub (ADR-052).</summary>
public sealed class LegacyWikiAiPromptMigrationService(
    WikiDbContext wikiDb,
    AiDbContext aiDb,
    PromptHubService hub,
    WikiAuthorizer authz) : ILegacyWikiAiPromptMigration
{
    private const string LegacyTagPrefix = "lwa:";
    public static readonly Error Forbidden = new("legacy_ai_prompt.forbidden", "Only a workspace administrator may migrate legacy AI prompts.", ErrorKind.Forbidden);

    public async Task<Result<LegacyWikiAiPromptStatusDto>> StatusAsync(CancellationToken ct)
    {
        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<LegacyWikiAiPromptStatusDto>.Failure(Forbidden);
        }

        var legacy = await wikiDb.AiPrompts.AsNoTracking().ToListAsync(ct).ConfigureAwait(false);
        var enabled = legacy.Count(p => p.IsEnabled);
        var disabled = legacy.Count - enabled;
        var migrated = 0;
        var pendingEnabled = 0;
        var pendingDisabled = 0;
        foreach (var p in legacy)
        {
            var tag = LegacyTagPrefix + p.Id.ToString("N");
            if (await AlreadyMigratedAsync(tag, ct).ConfigureAwait(false))
            {
                migrated++;
                continue;
            }

            if (p.IsEnabled)
            {
                pendingEnabled++;
            }
            else
            {
                pendingDisabled++;
            }
        }

        return Result<LegacyWikiAiPromptStatusDto>.Success(new LegacyWikiAiPromptStatusDto(legacy.Count, enabled, disabled, migrated, pendingEnabled, pendingDisabled));
    }

    public async Task<Result<LegacyWikiAiPromptMigrationResult>> MigrateAsync(bool includeDisabled, CancellationToken ct)
    {
        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<LegacyWikiAiPromptMigrationResult>.Failure(Forbidden);
        }

        var legacy = await wikiDb.AiPrompts.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Name).ToListAsync(ct).ConfigureAwait(false);
        if (legacy.Count == 0)
        {
            return Result<LegacyWikiAiPromptMigrationResult>.Success(new LegacyWikiAiPromptMigrationResult(0, 0, 0, []));
        }

        var migrated = 0;
        var skipped = 0;
        var failed = 0;
        var errors = new List<string>();
        foreach (var p in legacy)
        {
            if (!p.IsEnabled && !includeDisabled)
            {
                skipped++;
                continue;
            }

            var tag = LegacyTagPrefix + p.Id.ToString("N");
            if (await AlreadyMigratedAsync(tag, ct).ConfigureAwait(false))
            {
                skipped++;
                continue;
            }

            try
            {
                var detail = await CreateFromLegacyAsync(p, tag, ct).ConfigureAwait(false);
                if (!detail.IsSuccess)
                {
                    failed++;
                    errors.Add($"{p.Name}: {detail.Error!.Code}");
                    continue;
                }

                var id = detail.Value.Prompt.Id;
                if (p.IsEnabled)
                {
                    var published = await hub.PublishAsync(id, "Migrated from legacy AI prompts", ct).ConfigureAwait(false);
                    if (!published.IsSuccess)
                    {
                        failed++;
                        errors.Add($"{p.Name}: {published.Error!.Code}");
                        continue;
                    }

                    _ = await hub.SetVisibilityAsync(id, PromptVisibility.Tenant, ct).ConfigureAwait(false);
                }
                else
                {
                    _ = await hub.SetStatusAsync(id, PromptStatus.Archived, ct).ConfigureAwait(false);
                }

                migrated++;
            }
            catch (Exception ex)
            {
                failed++;
                errors.Add($"{p.Name}: {ex.Message}");
            }
        }

        return Result<LegacyWikiAiPromptMigrationResult>.Success(new LegacyWikiAiPromptMigrationResult(migrated, skipped, failed, errors));
    }

    private async Task<bool> IsAdminAsync(CancellationToken ct) =>
        (await authz.PrincipalAsync(ct).ConfigureAwait(false)).IsTenantAdministrator;

    private async Task<bool> AlreadyMigratedAsync(string tag, CancellationToken ct) =>
        await aiDb.Prompts.AsNoTracking().AnyAsync(p => ("," + p.Tags + ",").Contains("," + tag + ","), ct).ConfigureAwait(false);

    private async Task<Result<PromptDetailDto>> CreateFromLegacyAsync(WikiAiPrompt p, string legacyTag, CancellationToken ct)
    {
        var contexts = new List<string>();
        if (p.AllowOnPage)
        {
            contexts.Add("page");
        }

        if (p.AllowOnSelection)
        {
            contexts.Add("selection");
        }

        if (contexts.Count == 0)
        {
            contexts.Add("generic");
        }

        var body = BuildContentText(p);
        var docJson = PlainTextToDocument(body);
        var tags = new List<string> { "legacy-wiki-ai", legacyTag };
        if (!string.IsNullOrWhiteSpace(p.Category))
        {
            tags.Add(p.Category.Trim().ToLowerInvariant());
        }

        var modes = PromptModes.Automatic | PromptModes.Copy;
        var input = new PromptInput(
            p.Name.Trim(),
            BuildDescription(p),
            null,
            tags,
            "any",
            contexts,
            modes,
            JsonDocument.Parse(docJson).RootElement.Clone(),
            "Migrated from legacy AI prompt",
            null);
        return await hub.CreateAsync(input, ct).ConfigureAwait(false);
    }

    private static string BuildDescription(WikiAiPrompt p)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(p.Description))
        {
            parts.Add(p.Description.Trim());
        }

        parts.Add($"Legacy id: {p.Id:D}");
        if (!string.IsNullOrWhiteSpace(p.Icon))
        {
            parts.Add($"Icon: {p.Icon}");
        }

        return string.Join("\n", parts);
    }

    private static string BuildContentText(WikiAiPrompt p)
    {
        var user = p.UserPromptTemplate;
        var contentVar = p.AllowOnSelection && !p.AllowOnPage
            ? "{{selection.text}}"
            : p.AllowOnPage && !p.AllowOnSelection
                ? "{{page.content}}"
                : "{{page.content}}\n\n{{selection.text}}";
        user = user.Replace("{{content}}", contentVar, StringComparison.OrdinalIgnoreCase);

        if (!user.Contains("{{page.", StringComparison.Ordinal) && p.AllowOnPage && !user.Contains("{{selection.", StringComparison.Ordinal))
        {
            user = user.TrimEnd() + "\n\n" + contentVar;
        }

        if (!string.IsNullOrWhiteSpace(p.SystemPrompt))
        {
            return p.SystemPrompt.Trim() + "\n\n" + user;
        }

        return user;
    }

    private static string PlainTextToDocument(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var paragraphs = lines.Length == 0 ? [""] : lines;
        var content = paragraphs.Select(line => new { type = "paragraph", content = new[] { new { type = "text", text = line } } }).ToArray();
        var doc = new { schema = "raavi.doc", schemaVersion = 7, doc = new { type = "doc", content } };
        return JsonSerializer.Serialize(doc);
    }
}