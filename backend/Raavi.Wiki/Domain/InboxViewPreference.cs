using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user unified inbox UI prefs (P1.02).</summary>
public sealed class InboxViewPreference : Entity, ITenantOwned
{
    private InboxViewPreference() { }

    public const int MaxFilterLength = 16;

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string Filter { get; private set; } = "all";

    public bool ShowArchived { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static InboxViewPreference Create(Guid userId, DateTimeOffset now) =>
        new() { UserId = userId, UpdatedAt = now };

    public void Update(string filter, bool showArchived, DateTimeOffset now)
    {
        Filter = filter;
        ShowArchived = showArchived;
        UpdatedAt = now;
    }
}