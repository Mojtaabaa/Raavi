using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user or per-guest personal read highlights on a page (decorations only; not part of document JSON).</summary>
public sealed class ContentPagePersonalHighlights : Entity, ITenantOwned
{
    public const int MaxJsonLength = 262_144;

    private ContentPagePersonalHighlights() { }

    public Guid TenantId { get; private set; }

    public Guid? UserId { get; private set; }

    public Guid? GuestId { get; private set; }

    public Guid ContentId { get; private set; }

    public string Json { get; private set; } = "[]";

    public DateTimeOffset UpdatedAt { get; private set; }

    public static ContentPagePersonalHighlights CreateForUser(Guid userId, Guid contentId, DateTimeOffset now) =>
        new() { UserId = userId, ContentId = contentId, UpdatedAt = now };

    public static ContentPagePersonalHighlights CreateForGuest(Guid guestId, Guid contentId, DateTimeOffset now) =>
        new() { GuestId = guestId, ContentId = contentId, UpdatedAt = now };

    public void ReplaceJson(string json, DateTimeOffset now)
    {
        Json = json;
        UpdatedAt = now;
    }
}