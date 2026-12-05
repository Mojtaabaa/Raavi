namespace Raavi.Application.Abstractions.Migration;

/// <summary>Resolves migrated content by Confluence (or other) source identity.</summary>
public interface IMigrationImportedContentLookup
{
    Task<Guid?> FindContentIdBySourceAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken = default);
}