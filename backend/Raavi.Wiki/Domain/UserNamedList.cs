using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Named user list / collection (P1.05).</summary>
public sealed class UserNamedList : Entity, ITenantOwned
{
    private UserNamedList() { }

    public const int MaxNameLength = 120;

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string Name { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static UserNamedList Create(Guid userId, string name, DateTimeOffset now) =>
        new() { UserId = userId, Name = name, CreatedAt = now, UpdatedAt = now };

    public void Rename(string name, DateTimeOffset now)
    {
        Name = name;
        UpdatedAt = now;
    }
}

public sealed class UserNamedListItem : Entity, ITenantOwned
{
    private UserNamedListItem() { }

    public const int MaxKindLength = 16;

    public Guid TenantId { get; private set; }

    public Guid CollectionId { get; private set; }

    public string ItemKind { get; private set; } = "page";

    public Guid TargetId { get; private set; }

    public int SortOrder { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public static UserNamedListItem Create(Guid collectionId, string kind, Guid targetId, int sortOrder, DateTimeOffset now) =>
        new() { CollectionId = collectionId, ItemKind = kind, TargetId = targetId, SortOrder = sortOrder, AddedAt = now };
}

/// <summary>Read-only view grant on a named collection (P1.05 sharing v1).</summary>
public sealed class UserNamedListShare : Entity, ITenantOwned
{
    private UserNamedListShare() { }

    public Guid TenantId { get; private set; }

    public Guid CollectionId { get; private set; }

    public Guid GranteeUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserNamedListShare Create(Guid collectionId, Guid granteeUserId, DateTimeOffset now) =>
        new() { CollectionId = collectionId, GranteeUserId = granteeUserId, CreatedAt = now };
}

/// <summary>Read-only view grant for a workspace group (P1.05 group sharing).</summary>
public sealed class UserNamedListGroupShare : Entity, ITenantOwned
{
    private UserNamedListGroupShare() { }

    public Guid TenantId { get; private set; }

    public Guid CollectionId { get; private set; }

    public Guid GranteeGroupId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserNamedListGroupShare Create(Guid collectionId, Guid granteeGroupId, DateTimeOffset now) =>
        new() { CollectionId = collectionId, GranteeGroupId = granteeGroupId, CreatedAt = now };
}