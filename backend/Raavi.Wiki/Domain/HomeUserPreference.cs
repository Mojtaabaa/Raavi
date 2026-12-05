using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user home dashboard widget visibility (P1.01).</summary>
public sealed class HomeUserPreference : Entity, ITenantOwned
{
    private HomeUserPreference() { }

    public const int MaxWidgetsJsonLength = 4096;

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string WidgetsJson { get; private set; } = "{}";

    public DateTimeOffset UpdatedAt { get; private set; }

    public static HomeUserPreference Create(Guid userId, DateTimeOffset now) =>
        new() { UserId = userId, WidgetsJson = "{}", UpdatedAt = now };

    public void SetWidgetsJson(string json, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(json);
        if (json.Length > MaxWidgetsJsonLength)
        {
            throw new DomainException("home.widgets_too_large", "Home layout payload is too large.");
        }

        WidgetsJson = json;
        UpdatedAt = now;
    }
}