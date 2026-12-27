using Microsoft.EntityFrameworkCore;
using Raavi.AI.Persistence;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;

namespace Raavi.AI.Handoff;

public sealed record HandoffUserPreferenceDto(
    Guid? PreferredProviderId,
    Guid? LastProviderId,
    string? DefaultPrompt,
    bool ConfirmBeforeTransfer);

public sealed record UpdateHandoffPreferenceRequest(
    Guid? PreferredProviderId,
    Guid? LastProviderId,
    string? DefaultPrompt,
    bool? ConfirmBeforeTransfer);

public sealed class AiHandoffPreferenceService(
    AiDbContext db,
    ICurrentUser current,
    IClock clock,
    HandoffProviderCatalog catalog)
{
    public async Task<Result<HandoffUserPreferenceDto>> GetAsync(CancellationToken ct)
    {
        var row = await LoadOrDefaultAsync(ct).ConfigureAwait(false);
        return Result<HandoffUserPreferenceDto>.Success(ToDto(row));
    }

    public async Task<Result<HandoffUserPreferenceDto>> UpdateAsync(UpdateHandoffPreferenceRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var row = await db.HandoffUserPreferences.FirstOrDefaultAsync(p => p.UserId == current.UserId, ct).ConfigureAwait(false);
        if (row is null)
        {
            row = AiHandoffUserPreference.Create(current.UserId, clock.UtcNow);
            db.HandoffUserPreferences.Add(row);
        }

        if (body.PreferredProviderId is { } pref)
        {
            if (await catalog.FindEnabledAsync(pref, ct).ConfigureAwait(false) is null)
            {
                return Result<HandoffUserPreferenceDto>.Failure(new Error("handoff.provider_invalid", "Choose an enabled provider.", ErrorKind.Validation));
            }
        }

        if (body.LastProviderId is { } last)
        {
            if (await catalog.FindEnabledAsync(last, ct).ConfigureAwait(false) is null)
            {
                return Result<HandoffUserPreferenceDto>.Failure(new Error("handoff.provider_invalid", "Choose an enabled provider.", ErrorKind.Validation));
            }
        }

        row.Update(
            body.PreferredProviderId ?? row.PreferredProviderId,
            body.LastProviderId ?? row.LastProviderId,
            body.DefaultPrompt ?? row.DefaultPrompt,
            body.ConfirmBeforeTransfer ?? row.ConfirmBeforeTransfer);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<HandoffUserPreferenceDto>.Success(ToDto(row));
    }

    public async Task<HandoffProviderDto?> ResolveProviderAsync(Guid? preferredId, Guid? lastId, CancellationToken ct)
    {
        var enabled = await catalog.ListEnabledForUserAsync(ct).ConfigureAwait(false);
        if (enabled.Count == 0)
        {
            return null;
        }

        if (preferredId is { } p && enabled.FirstOrDefault(x => x.Id == p) is { } hit)
        {
            return hit;
        }

        if (lastId is { } l && enabled.FirstOrDefault(x => x.Id == l) is { } hit2)
        {
            return hit2;
        }

        return enabled.FirstOrDefault(x => x.IsDefault) ?? enabled[0];
    }

    private async Task<AiHandoffUserPreference> LoadOrDefaultAsync(CancellationToken ct)
    {
        var row = await db.HandoffUserPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == current.UserId, ct).ConfigureAwait(false);
        return row ?? AiHandoffUserPreference.Create(current.UserId, clock.UtcNow);
    }

    private static HandoffUserPreferenceDto ToDto(AiHandoffUserPreference row) =>
        new(row.PreferredProviderId, row.LastProviderId, row.DefaultPrompt, row.ConfirmBeforeTransfer);
}