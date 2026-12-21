namespace Raavi.Wiki.Configuration;

public sealed class PublicDocumentationOptions
{
    public const string Section = "Raavi:PublicDocumentation";

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// When true (default), a page marked public is readable anonymously at <c>/docs/{space}/{slug}</c> without enabling the space portal,
    /// without view-restriction blocking, and without extra admin checks beyond publish + the public flag.
    /// </summary>
    public bool SimplePublicPages { get; set; } = true;

    public int RateLimitPerMinute { get; set; } = 60;

    public int AttachmentTokenTtlHours { get; set; } = 24;

    public int PreviewTokenTtlHours { get; set; } = 4;

    /// <summary>HMAC secret for public attachment tokens (set via env / sandbox secrets).</summary>
    public string? AttachmentSigningKey { get; set; }

    /// <summary>Extra <c>Disallow</c> path prefixes in <c>robots.txt</c> (installation-specific).</summary>
    public string[] RobotsDisallowPaths { get; set; } = [];
}
