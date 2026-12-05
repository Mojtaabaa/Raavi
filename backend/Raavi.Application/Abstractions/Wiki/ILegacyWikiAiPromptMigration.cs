using Raavi.Application.Common;

namespace Raavi.Application.Abstractions.Wiki;

public sealed record LegacyWikiAiPromptMigrationResult(int Migrated, int Skipped, int Failed, IReadOnlyList<string> Errors);

public sealed record LegacyWikiAiPromptStatusDto(int Total, int Enabled, int Disabled, int AlreadyMigrated, int Pending, int PendingDisabled);

/// <summary>One-time migration from legacy wiki <c>content.AiPrompts</c> into Prompt Hub (implemented in the API host).</summary>
public interface ILegacyWikiAiPromptMigration
{
    Task<Result<LegacyWikiAiPromptStatusDto>> StatusAsync(CancellationToken ct);

    Task<Result<LegacyWikiAiPromptMigrationResult>> MigrateAsync(bool includeDisabled, CancellationToken ct);
}