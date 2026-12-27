namespace Raavi.Wiki.Application;

public sealed class OutlookCalendarOptions
{
    public const string Section = "Raavi:Calendar:Outlook";
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    /// <summary>"common" for multi-tenant, or a specific tenant GUID/domain.</summary>
    public string TenantId { get; set; } = "common";
    public bool Enabled => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

public sealed class GoogleCalendarOptions
{
    public const string Section = "Raavi:Calendar:Google";
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public bool Enabled => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
