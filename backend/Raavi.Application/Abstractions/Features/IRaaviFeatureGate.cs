namespace Raavi.Application.Abstractions.Features;

/// <summary>Effective feature flags: installation defaults from config, narrowed per workspace in SQL.</summary>
public interface IRaaviFeatureGate
{
    bool IsGloballyEnabled(string featureKey);

    Task<bool> IsEnabledAsync(string featureKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, bool>> GetEffectiveAsync(CancellationToken cancellationToken = default);
}