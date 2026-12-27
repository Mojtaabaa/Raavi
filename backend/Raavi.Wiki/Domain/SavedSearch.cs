using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user saved smart-search query (EKOS-1.5).</summary>
public sealed class SavedSearch : Entity, ITenantOwned
{
    private SavedSearch() { }

    public const int MaxNameLength = 80;
    public const int MaxQueryJsonLength = 4096;

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string Name { get; private set; } = "";

    public string QueryJson { get; private set; } = "{}";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static SavedSearch Create(Guid id, Guid userId, string name, string queryJson, DateTimeOffset at) =>
        new()
        {
            Id = id,
            UserId = userId,
            Name = name,
            QueryJson = queryJson,
            CreatedAt = at,
            UpdatedAt = at,
        };

    public void Update(string name, string queryJson, DateTimeOffset at)
    {
        Name = name;
        QueryJson = queryJson;
        UpdatedAt = at;
    }
}