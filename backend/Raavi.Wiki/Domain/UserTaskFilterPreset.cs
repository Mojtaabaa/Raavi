using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user saved task board/list view (P3.01).</summary>
public sealed class UserTaskFilterPreset : Entity, ITenantOwned
{
    private UserTaskFilterPreset() { }

    public const int MaxNameLength = 80;
    public const int MaxSpaceKeyLength = 64;
    public const int MaxFilterLength = 8;
    public const int MaxSourceKindLength = 8;
    public const int MaxLayoutLength = 16;

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string Name { get; private set; } = "";

    public string? SpaceKey { get; private set; }

    public string StatusFilter { get; private set; } = "Open";

    public string SourceKind { get; private set; } = "Native";

    public string Layout { get; private set; } = "list";

    public bool ShowArchived { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static UserTaskFilterPreset Create(
        Guid id,
        Guid userId,
        string name,
        string? spaceKey,
        string statusFilter,
        string sourceKind,
        string layout,
        bool showArchived,
        DateTimeOffset updatedAt) =>
        new()
        {
            Id = id,
            UserId = userId,
            Name = name,
            SpaceKey = spaceKey,
            StatusFilter = statusFilter,
            SourceKind = sourceKind,
            Layout = layout,
            ShowArchived = showArchived,
            UpdatedAt = updatedAt,
        };

    public void Update(
        string name,
        string? spaceKey,
        string statusFilter,
        string sourceKind,
        string layout,
        bool showArchived,
        DateTimeOffset updatedAt)
    {
        Name = name;
        SpaceKey = spaceKey;
        StatusFilter = statusFilter;
        SourceKind = sourceKind;
        Layout = layout;
        ShowArchived = showArchived;
        UpdatedAt = updatedAt;
    }
}