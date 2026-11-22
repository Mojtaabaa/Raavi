namespace Raavi.Wiki.Domain;

/// <summary>
/// Per-user OAuth connection to an external calendar provider (Outlook/Google).
/// Tokens are encrypted with ASP.NET Data Protection before storage.
/// </summary>
public sealed class PersonalCalendarLink
{
    public Guid Id { get; init; }
    public Guid TenantId { get; init; }
    public Guid UserId { get; init; }

    /// <summary>"outlook" or "google"</summary>
    public string Provider { get; init; } = string.Empty;

    /// <summary>Display label (e.g. user@outlook.com) — never used for auth.</summary>
    public string CalendarEmail { get; set; } = string.Empty;

    public string ProtectedAccessToken { get; set; } = string.Empty;
    public string ProtectedRefreshToken { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset ConnectedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}
