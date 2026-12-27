using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Features;
using Raavi.Application.Common;
using Raavi.Infrastructure.Features;
using Raavi.Tenancy.Persistence;

namespace Raavi.Tenancy.Application;

public sealed record TenantFeatureSettingsDto(
    IReadOnlyDictionary<string, bool> Global,
    IReadOnlyDictionary<string, bool> Effective,
    IReadOnlyList<string> Disabled);

public sealed record UpdateTenantFeaturesRequest(IReadOnlyList<string>? Disabled);

public sealed class FeatureSettingsService(RaaviFeatureService features, TenancyDbContext db, IOptionsMonitor<RaaviFeatureOptions> global)
{
    public static readonly Error KeyInvalid = new("feature.key_invalid", "Unknown or non-manageable feature.", ErrorKind.Validation);

    public async Task<Result<TenantFeatureSettingsDto>> GetAsync(CancellationToken ct)
    {
        var effective = await features.GetEffectiveAsync(ct).ConfigureAwait(false);
        var row = await features.LoadOrCreateRowAsync(ct).ConfigureAwait(false);
        return Result<TenantFeatureSettingsDto>.Success(Build(global.CurrentValue, effective, row.GetDisabled()));
    }

    public async Task<Result<TenantFeatureSettingsDto>> UpdateAsync(UpdateTenantFeaturesRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requested = (request.Disabled ?? []).Distinct(StringComparer.Ordinal).ToList();
        var allowed = RaaviFeatures.TenantManageable.ToHashSet(StringComparer.Ordinal);
        if (requested.Any(k => !allowed.Contains(k)))
        {
            return Result<TenantFeatureSettingsDto>.Failure(KeyInvalid);
        }

        var options = global.CurrentValue;
        foreach (var key in requested)
        {
            if (!options.TryGet(key, out var g) || !g)
            {
                return Result<TenantFeatureSettingsDto>.Failure(new Error("feature.not_globally_available", "This feature is off for the whole installation.", ErrorKind.Validation));
            }
        }

        var row = await features.LoadOrCreateRowAsync(ct).ConfigureAwait(false);
        row.SetDisabled(requested);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var effective = await features.GetEffectiveAsync(ct).ConfigureAwait(false);
        return Result<TenantFeatureSettingsDto>.Success(Build(options, effective, row.GetDisabled()));
    }

    private static TenantFeatureSettingsDto Build(RaaviFeatureOptions options, IReadOnlyDictionary<string, bool> effective, IReadOnlySet<string> disabled)
    {
        var global = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var key in RaaviFeatures.TenantManageable)
        {
            global[key] = options.TryGet(key, out var g) && g;
        }

        return new TenantFeatureSettingsDto(global, effective, disabled.Order(StringComparer.Ordinal).ToList());
    }
}