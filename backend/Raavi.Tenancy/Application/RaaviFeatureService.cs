using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Features;
using Raavi.Infrastructure.Features;
using Raavi.Tenancy.Domain;
using Raavi.Tenancy.Persistence;

namespace Raavi.Tenancy.Application;

public sealed class RaaviFeatureService(TenancyDbContext db, IOptionsMonitor<RaaviFeatureOptions> global) : IRaaviFeatureGate
{
    public bool IsGloballyEnabled(string featureKey)
    {
        var options = global.CurrentValue;
        return options.TryGet(featureKey, out var on) && on;
    }

    public async Task<bool> IsEnabledAsync(string featureKey, CancellationToken cancellationToken = default)
    {
        if (!IsGloballyEnabled(featureKey))
        {
            return false;
        }

        var disabled = await GetDisabledSetAsync(cancellationToken).ConfigureAwait(false);
        return !disabled.Contains(featureKey);
    }

    public async Task<IReadOnlyDictionary<string, bool>> GetEffectiveAsync(CancellationToken cancellationToken = default)
    {
        var options = global.CurrentValue;
        var disabled = await GetDisabledSetAsync(cancellationToken).ConfigureAwait(false);
        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var key in RaaviFeatures.TenantManageable)
        {
            if (options.TryGet(key, out var g) && g)
            {
                result[key] = !disabled.Contains(key);
            }
            else
            {
                result[key] = false;
            }
        }

        foreach (var extra in new[] { RaaviFeatures.Ai, RaaviFeatures.Collaboration, RaaviFeatures.Automation, RaaviFeatures.ConfluenceImport })
        {
            result[extra] = options.TryGet(extra, out var g) && g;
        }

        return result;
    }

    private async Task<HashSet<string>> GetDisabledSetAsync(CancellationToken cancellationToken)
    {
        var row = await db.TenantFeatureFlags.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? [] : row.GetDisabled().ToHashSet(StringComparer.Ordinal);
    }

    internal async Task<TenantFeatureFlags> LoadOrCreateRowAsync(CancellationToken cancellationToken)
    {
        var row = await db.TenantFeatureFlags.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is not null)
        {
            return row;
        }

        row = TenantFeatureFlags.CreateEmpty();
        db.TenantFeatureFlags.Add(row);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return row;
    }
}