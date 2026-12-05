using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user favourite marker for a wiki page (tenant-scoped).</summary>
public sealed class ContentPageFavorite : Entity, ITenantOwned
{
    private ContentPageFavorite() { }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static ContentPageFavorite Create(Guid userId, Guid contentId, DateTimeOffset now) =>
        new() { UserId = userId, ContentId = contentId, CreatedAt = now };
}