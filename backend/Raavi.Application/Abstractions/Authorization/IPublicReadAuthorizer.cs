namespace Raavi.Application.Abstractions.Authorization;

/// <summary>Anonymous public-documentation read gate (ADR-058). No synthetic principal.</summary>
public interface IPublicReadAuthorizer
{
    Task<bool> IsTenantFeatureEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>True when portal is enabled, space is active, page is current with a published version and explicit <c>IsPublic</c>.</summary>
    Task<bool> CanReadPageAsync(Guid contentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetPublicPageIdsInSpaceAsync(Guid spaceId, CancellationToken cancellationToken = default);

    /// <summary>True when view restrictions on an ancestor block anonymous readers.</summary>
    Task<bool> ViewRestrictionsBlockPublicAsync(Guid contentId, CancellationToken cancellationToken = default);
}
