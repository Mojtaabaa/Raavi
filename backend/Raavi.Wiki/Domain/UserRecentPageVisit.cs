using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user recently viewed wiki page (P1.01).</summary>
public sealed class UserRecentPageVisit : Entity, ITenantOwned
{
    private UserRecentPageVisit() { }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public DateTimeOffset VisitedAt { get; private set; }

    public static UserRecentPageVisit Create(Guid userId, Guid contentId, DateTimeOffset visitedAt) =>
        new() { UserId = userId, ContentId = contentId, VisitedAt = visitedAt };

    public void Touch(DateTimeOffset visitedAt) => VisitedAt = visitedAt;
}