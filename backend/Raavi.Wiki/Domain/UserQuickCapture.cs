using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user quick capture queue item (P1.04 / P2.06).</summary>
public sealed class UserQuickCapture : Entity, ITenantOwned
{
    private UserQuickCapture() { }

    public const int MaxKindLength = 8;
    public const int MaxTitleLength = 500;
    public const int MaxBodyLength = 8000;
    public const int MaxSpaceKeyLength = 64;
    public const int MaxNormalizedUrlLength = 2048;

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string Kind { get; private set; } = "note";

    public string Title { get; private set; } = "";

    public string Body { get; private set; } = "";

    public string? SpaceKey { get; private set; }

    public string? NormalizedUrl { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserQuickCapture Create(
        Guid id,
        Guid userId,
        string kind,
        string title,
        string body,
        string? spaceKey,
        string? normalizedUrl,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = id,
            UserId = userId,
            Kind = kind,
            Title = title,
            Body = body,
            SpaceKey = spaceKey,
            NormalizedUrl = normalizedUrl,
            CreatedAt = createdAt,
        };

    public void Update(string kind, string title, string body, string? spaceKey, string? normalizedUrl, DateTimeOffset createdAt)
    {
        Kind = kind;
        Title = title;
        Body = body;
        SpaceKey = spaceKey;
        NormalizedUrl = normalizedUrl;
        CreatedAt = createdAt;
    }
}