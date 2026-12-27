namespace Raavi.Wiki.WebImport;

public sealed class WebImportOptions
{
    public const string Section = "Raavi:WebImport";

    public int TimeoutSeconds { get; set; } = 30;

    public int MaxResponseBytes { get; set; } = 5 * 1024 * 1024;

    public int MaxRedirects { get; set; } = 5;

    public int MaxImages { get; set; } = 32;

    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;

    public int PreviewTtlMinutes { get; set; } = 60;

    public int MaxUrlLength { get; set; } = 2048;

    public string ExtractorVersion { get; set; } = "SmartReader-0.9.3";
}