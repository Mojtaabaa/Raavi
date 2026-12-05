using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.AI.Handoff;

/// <summary>Per-tenant external AI handoff destination (client-side clipboard workflow; no API keys).</summary>
public sealed class AiHandoffProvider : Entity, ITenantOwned
{
    public const int MaxNameLength = 64;
    public const int MaxDisplayNameLength = 120;
    public const int MaxDescriptionLength = 500;
    public const int MaxUrlLength = 500;
    public const int MaxIconLength = 64;

    private AiHandoffProvider() { }

    public Guid TenantId { get; private set; }

    /// <summary>Stable internal key (e.g. <c>chatgpt</c>).</summary>
    public string Name { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string BaseUrl { get; private set; } = string.Empty;

    public string? Icon { get; private set; }

    public bool IsEnabled { get; private set; } = true;

    public int SortOrder { get; private set; }

    public bool IsDefault { get; private set; }

    public HandoffOpenMode OpenMode { get; private set; } = HandoffOpenMode.NewTab;

    public static AiHandoffProvider Create(string name, string displayName, string? description, string baseUrl, string? icon, bool isEnabled, int sortOrder, bool isDefault, HandoffOpenMode openMode)
    {
        var row = new AiHandoffProvider();
        row.Apply(name, displayName, description, baseUrl, icon, isEnabled, sortOrder, isDefault, openMode);
        return row;
    }

    public void Update(string name, string displayName, string? description, string baseUrl, string? icon, bool isEnabled, int sortOrder, bool isDefault, HandoffOpenMode openMode) =>
        Apply(name, displayName, description, baseUrl, icon, isEnabled, sortOrder, isDefault, openMode);

    private void Apply(string name, string displayName, string? description, string baseUrl, string? icon, bool isEnabled, int sortOrder, bool isDefault, HandoffOpenMode openMode)
    {
        Name = NormalizeName(name);
        DisplayName = NormalizeDisplay(displayName);
        Description = NormalizeOptional(description, MaxDescriptionLength);
        BaseUrl = NormalizeUrl(baseUrl);
        Icon = NormalizeOptional(icon, MaxIconLength);
        IsEnabled = isEnabled;
        SortOrder = sortOrder;
        IsDefault = isDefault;
        OpenMode = openMode;
    }

    public static string NormalizeName(string name)
    {
        var n = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (n.Length is 0 or > MaxNameLength || n.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_')))
        {
            throw new DomainException("handoff.name_invalid", "Provider name must use letters, digits, hyphens or underscores.");
        }

        return n;
    }

    private static string NormalizeDisplay(string displayName)
    {
        var d = (displayName ?? string.Empty).Trim();
        if (d.Length is 0 or > MaxDisplayNameLength)
        {
            throw new DomainException("handoff.display_invalid", "Display name is required.");
        }

        return d;
    }

    private static string NormalizeUrl(string baseUrl)
    {
        var u = (baseUrl ?? string.Empty).Trim();
        if (!HandoffUrlRules.IsSafeBaseUrl(u))
        {
            throw new DomainException("handoff.url_invalid", "Base URL must be a valid http(s) address.");
        }

        return u.TrimEnd('/');
    }

    private static string? NormalizeOptional(string? value, int max)
    {
        var v = (value ?? string.Empty).Trim();
        if (v.Length == 0)
        {
            return null;
        }

        if (v.Length > max || v.Any(char.IsControl))
        {
            throw new DomainException("handoff.field_invalid", "One of the fields is too long or invalid.");
        }

        return v;
    }
}