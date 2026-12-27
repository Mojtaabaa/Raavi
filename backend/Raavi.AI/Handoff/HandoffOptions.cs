namespace Raavi.AI.Handoff;

public sealed class HandoffOptions
{
    public const string Section = "Raavi:Handoff";

    public int MaxContentLength { get; set; } = 200_000;

    public List<HandoffProviderSeed> DefaultProviders { get; set; } = [];
}

public sealed class HandoffProviderSeed
{
    public string Name { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public string? Icon { get; set; }

    public bool IsEnabled { get; set; } = true;

    public int SortOrder { get; set; }

    public bool IsDefault { get; set; }

    public string OpenMode { get; set; } = "NewTab";
}