namespace Raavi.Application.Abstractions.Tenancy;

/// <summary>Read-only tenant settings needed outside the Tenancy module (no writes).</summary>
public interface ITenantSettingsReader
{
    ValueTask<bool> AllowShareLinksAsync(CancellationToken cancellationToken = default);
}