using System.Text.RegularExpressions;
using Raavi.Domain.Common;

namespace Raavi.Tenancy.Domain;

/// <summary>Per-tenant page body styling and safe analytics hooks (SQL, RLS). No arbitrary script/HTML.</summary>
public sealed partial class TenantWebPresentation : Entity, ITenantOwned
{
    public const int MaxExtraClassLength = 128;
    public const int MaxExtraCssLength = 8000;
    public const int MaxAnalyticsIdLength = 32;

    private static readonly Regex CssClassPattern = CssClassRegex();
    private static readonly Regex Ga4Pattern = Ga4Regex();

    private TenantWebPresentation() { }

    public Guid TenantId { get; private set; }

    /// <summary>Extra CSS class names appended to the read-only page body wrapper (e.g. <c>migrated-rtl</c>).</summary>
    public string? PageBodyExtraClass { get; private set; }

    /// <summary><c>auto</c>, <c>rtl</c> or <c>ltr</c> on the ProseMirror root.</summary>
    public string PageBodyDirection { get; private set; } = "auto";

    /// <summary>Additional CSS rules (sanitized; scoped by the SPA under tenant stylesheet id).</summary>
    public string? PageBodyExtraCss { get; private set; }

  public string? GoogleAnalyticsMeasurementId { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public static TenantWebPresentation CreateEmpty() => new() { PageBodyDirection = "auto" };

    public void Update(string? pageBodyExtraClass, string pageBodyDirection, string? pageBodyExtraCss, string? googleAnalyticsMeasurementId)
    {
        var dir = (pageBodyDirection ?? "auto").Trim().ToLowerInvariant();
        if (dir is not ("auto" or "rtl" or "ltr"))
        {
            throw new DomainException("presentation.direction_invalid", "Page direction must be auto, rtl or ltr.");
        }

        var cls = pageBodyExtraClass?.Trim();
        if (cls is { Length: > MaxExtraClassLength })
        {
            throw new DomainException("presentation.class_too_long", "Extra CSS class is too long.");
        }

        if (!string.IsNullOrEmpty(cls) && !CssClassPattern.IsMatch(cls))
        {
            throw new DomainException("presentation.class_invalid", "Extra CSS class contains invalid characters.");
        }

        var css = pageBodyExtraCss?.Trim();
        if (css is { Length: > MaxExtraCssLength })
        {
            throw new DomainException("presentation.css_too_long", "Extra CSS is too long.");
        }

        if (css is { Length: > 0 })
        {
            TenantWebPresentationCss.Validate(css);
        }

        var ga = googleAnalyticsMeasurementId?.Trim();
        if (ga is { Length: > 0 })
        {
            if (ga.Length > MaxAnalyticsIdLength || !Ga4Pattern.IsMatch(ga))
            {
                throw new DomainException("presentation.analytics_invalid", "Google Analytics measurement id is invalid.");
            }
        }
        else
        {
            ga = null;
        }

        PageBodyExtraClass = string.IsNullOrEmpty(cls) ? null : cls;
        PageBodyDirection = dir;
        PageBodyExtraCss = string.IsNullOrEmpty(css) ? null : css;
        GoogleAnalyticsMeasurementId = ga;
    }

    [GeneratedRegex("^[a-zA-Z][\\w-]{0,127}(?:\\s+[a-zA-Z][\\w-]{0,127})*$", RegexOptions.CultureInvariant)]
    private static partial Regex CssClassRegex();

    [GeneratedRegex("^G-[A-Z0-9]{6,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex Ga4Regex();
}

public static class TenantWebPresentationCss
{
    private static readonly string[] Blocked = ["<", ">", "javascript:", "expression(", "behavior:", "@import", "url(", "data:"];

    public static void Validate(string css)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(css);
        var lower = css.ToLowerInvariant();
        foreach (var token in Blocked)
        {
            if (lower.Contains(token, StringComparison.Ordinal))
            {
                throw new DomainException("presentation.css_unsafe", "Extra CSS contains disallowed constructs.");
            }
        }
    }
}