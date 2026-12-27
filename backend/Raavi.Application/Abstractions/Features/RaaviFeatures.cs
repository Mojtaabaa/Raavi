namespace Raavi.Application.Abstractions.Features;

/// <summary>Stable keys for <c>Raavi:Features</c> and tenant narrowing.</summary>
public static class RaaviFeatures
{
    public const string Wiki = "Wiki";
    public const string Whiteboards = "Whiteboards";
    public const string Slides = "Slides";
    public const string Databases = "Databases";
    public const string Calendar = "Calendar";
    public const string Tasks = "Tasks";
    public const string Workflows = "Workflows";

    /// <summary>Also listed in <c>feature-flags.json</c> but not toggled per workspace in v1.</summary>
    public const string Collaboration = "Collaboration";
    public const string Automation = "Automation";
    public const string Ai = "AI";
    public const string ConfluenceImport = "ConfluenceImport";

    public static readonly IReadOnlyList<string> TenantManageable =
    [
        Wiki,
        Whiteboards,
        Slides,
        Databases,
        Calendar,
        Tasks,
        Workflows,
    ];
}