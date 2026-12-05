using Raavi.Application.Common;

namespace Raavi.Application.Abstractions.Integrations;

public sealed record MigratedPageInfo(Guid ContentId, string SpaceKey, string Title, string CanonicalUrl);

/// <summary>Maps Confluence (or other) migration ids to live Raavi pages.</summary>
public interface IMigratedPageResolver
{
    Task<Result<MigratedPageInfo>> ResolveBySourceAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken);

    /// <summary>Integration callers (e.g. Templar with inbound API key): map source id only; no content authorization.</summary>
    Task<Result<MigratedPageInfo>> ResolveBySourceForIntegrationAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken);
}