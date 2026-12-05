namespace Raavi.Application.Abstractions.Tenancy;

/// <summary>Bumps the tenant ACL version stamp when grants, restrictions, or group membership changes (ADR-012).</summary>
public interface IAclRevisionService
{
    Task BumpAsync(CancellationToken cancellationToken = default);
}