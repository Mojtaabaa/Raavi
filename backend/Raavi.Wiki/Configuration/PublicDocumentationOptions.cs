namespace Raavi.Wiki.Configuration;

public sealed class PublicDocumentationOptions
{
    public const string Section = "Raavi:PublicDocumentation";

    public bool Enabled { get; set; } = true;

    public int RateLimitPerMinute { get; set; } = 60;

    public int AttachmentTokenTtlHours { get; set; } = 24;

    public int PreviewTokenTtlHours { get; set; } = 4;

    /// <summary>HMAC secret for public attachment tokens (set via env / sandbox secrets).</summary>
    public string? AttachmentSigningKey { get; set; }
}
